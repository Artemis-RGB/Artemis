using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Artemis.Core.DeviceProviders;
using Artemis.Core.Providers;
using Artemis.Core.Services.Core;
using Artemis.Core.Services.Models;
using Artemis.Storage.Entities.Surface;
using Artemis.Storage.Repositories.Interfaces;
using RGB.NET.Core;
using Serilog;
using SkiaSharp;

namespace Artemis.Core.Services;

/// <summary>
///     Keeps the devices of all running device providers.
///     <para>
///         Every change to the device lists runs on one worker, in the order it was requested, and every event is raised
///         there. RGB.NET's handlers only post to the worker. The lists are immutable snapshots: whoever reads them can
///         enumerate them on any thread while the worker publishes new ones.
///     </para>
/// </summary>
internal partial class DeviceService : IDeviceService, IDisposable
{
    // How long stopping providers wait for the LEDs to be turned off
    private static readonly TimeSpan TurnOffTimeout = TimeSpan.FromSeconds(2);

    private readonly ILogger _logger;
    private readonly IPluginManagementService _pluginManagementService;
    private readonly IDeviceRepository _deviceRepository;
    private readonly Lazy<IRenderService> _renderService;
    private readonly Func<List<ILayoutProvider>> _getLayoutProviders;
    private readonly DeviceWorker _worker;
    private readonly SemaphoreSlim _controlSemaphore = new(1, 1);

    // Only used on the worker
    private readonly Dictionary<IRGBDeviceProvider, DeviceProvider> _runningProviders = [];
    private ImmutableArray<ArtemisDevice> _deviceList = [];
    private volatile bool _controlReleased;

    // Written on the worker, read anywhere
    private volatile IReadOnlyCollection<ArtemisDevice> _devices = ImmutableArray<ArtemisDevice>.Empty;
    private volatile IReadOnlyCollection<ArtemisDevice> _enabledDevices = ImmutableArray<ArtemisDevice>.Empty;

    public DeviceService(ILogger logger,
        IPluginManagementService pluginManagementService,
        IDeviceRepository deviceRepository,
        Lazy<IRenderService> renderService,
        Func<List<ILayoutProvider>> getLayoutProviders)
    {
        _logger = logger;
        _pluginManagementService = pluginManagementService;
        _deviceRepository = deviceRepository;
        _renderService = renderService;
        _getLayoutProviders = getLayoutProviders;
        _worker = new DeviceWorker(logger);

        RenderScale.RenderScaleMultiplierChanged += RenderScaleOnRenderScaleMultiplierChanged;
    }

    public IReadOnlyCollection<ArtemisDevice> EnabledDevices => _enabledDevices;
    public IReadOnlyCollection<ArtemisDevice> Devices => _devices;

    /// <inheritdoc />
    public void IdentifyDevice(ArtemisDevice device)
    {
        BlinkDevice(device);
    }

    /// <inheritdoc />
    public void RequestRescan(DeviceProvider? deviceProvider = null)
    {
        _worker.Post(() =>
        {
            foreach ((IRGBDeviceProvider rgbDeviceProvider, DeviceProvider runningProvider) in _runningProviders)
            {
                if (deviceProvider != null && runningProvider != deviceProvider)
                    continue;

                _logger.Information("Rescanning devices of {DeviceProvider}", runningProvider.GetType().Name);
                rgbDeviceProvider.RequestRescan();
            }
        });
    }

    /// <summary>
    ///     Starts the RGB.NET provider of the given device provider and adds its devices. Called by the
    ///     <see cref="DeviceProvider" /> base class when the feature is enabled. Devices the provider finds later are added
    ///     when it reports them.
    /// </summary>
    internal void AddDeviceProvider(DeviceProvider deviceProvider)
    {
        _logger.Verbose("[AddDeviceProvider] Adding {DeviceProvider}", deviceProvider.GetType().Name);
        IRGBDeviceProvider rgbDeviceProvider = deviceProvider.RgbDeviceProvider
                                               ?? throw new ArtemisPluginException($"Device provider {deviceProvider.GetType().Name} has no RGB.NET provider");

        try
        {
            // Before starting, so no change during the start is missed. Until the devices are added below, changes are
            // ignored, adding reads all devices the provider has at that point
            FollowProvider(rgbDeviceProvider);

            _logger.Verbose("[AddDeviceProvider] Starting device provider");
            ProviderStartResult startResult = StartDeviceProvider(rgbDeviceProvider);
            deviceProvider.StartProblems = startResult.Problems;
            if (startResult.Problems.Any(FailsDeviceProvider))
            {
                UnfollowProvider(rgbDeviceProvider);
                StopDeviceProvider(rgbDeviceProvider);
                throw CreateStartException(startResult);
            }

            // Problems that didn't keep the provider from starting, like a single device that failed to load or a service
            // that isn't running yet
            foreach (ProviderProblem problem in startResult.Problems)
                _logger.Warning(problem.Exception, "Device provider {deviceProvider} reported a problem: {problem}", deviceProvider.GetType().Name, problem.Message);

            if (startResult.State != ProviderState.Ready)
                _logger.Warning("Device provider {deviceProvider} isn't available yet ({state}), RGB.NET keeps trying to connect", deviceProvider.GetType().Name, startResult.State);
            else if (startResult.Devices.IsEmpty)
                _logger.Warning("Device provider {deviceProvider} has no devices", deviceProvider.GetType().Name);

            _logger.Verbose("[AddDeviceProvider] Adding devices of device provider");
            try
            {
                _worker.Run(() => AddProviderDevices(deviceProvider, rgbDeviceProvider));
            }
            catch
            {
                UnfollowProvider(rgbDeviceProvider);
                _worker.Run(() => RemoveProviderDevices(deviceProvider, rgbDeviceProvider));
                StopDeviceProvider(rgbDeviceProvider);
                throw;
            }
        }
        catch (Exception e)
        {
            _logger.Error(e, "Exception during device loading for device provider {deviceProvider}", deviceProvider.GetType().Name);
            throw;
        }
    }

    /// <summary>
    ///     Removes the devices of the given device provider and stops its RGB.NET provider. Called by the
    ///     <see cref="DeviceProvider" /> base class when the feature is disabled, which disposes the RGB.NET provider afterwards.
    /// </summary>
    internal void RemoveDeviceProvider(DeviceProvider deviceProvider, bool turnOffLeds)
    {
        _logger.Verbose("[RemoveDeviceProvider] Removing {DeviceProvider}", deviceProvider.GetType().Name);
        IRGBDeviceProvider? rgbDeviceProvider = deviceProvider.RgbDeviceProvider;

        try
        {
            // On the thread pool, so a caller on the UI thread can't deadlock the wait
            if (rgbDeviceProvider != null && turnOffLeds)
                Task.Run(() => TurnOffLedsAsync([(deviceProvider, rgbDeviceProvider)], TurnOffTimeout)).GetAwaiter().GetResult();

            if (rgbDeviceProvider != null)
                UnfollowProvider(rgbDeviceProvider);

            // When a device event handler disables the feature, this only queues the removal, the handler is waiting for
            // the feature. The provider still stops right away and the devices follow once the handler returned
            _worker.Run(() => RemoveProviderDevices(deviceProvider, rgbDeviceProvider));

            _logger.Verbose("[RemoveDeviceProvider] Stopping device provider");
            if (rgbDeviceProvider != null)
                StopDeviceProvider(rgbDeviceProvider);
        }
        catch (Exception e)
        {
            _logger.Error(e, "Exception during device removal for device provider {deviceProvider}", deviceProvider.GetType().Name);
            throw;
        }
    }

    /// <summary>
    ///     Returns a task that completes once all device changes requested or reported so far are processed and their events
    ///     raised. Don't wait for it from a handler of a device event.
    /// </summary>
    internal Task WhenIdleAsync()
    {
        return _worker.WhenIdleAsync();
    }

    /// <param name="leftHanded"></param>
    /// <inheritdoc />
    public void AutoArrangeDevices(bool leftHanded)
    {
        _worker.Run(() =>
        {
            SurfaceArrangement surfaceArrangement = SurfaceArrangement.GetDefaultArrangement(leftHanded);
            surfaceArrangement.Arrange(_deviceList.ToList());
            foreach (ArtemisDevice artemisDevice in _deviceList)
                artemisDevice.ApplyDefaultCategories();

            SaveDevices();
        });
    }

    /// <inheritdoc />
    public void LoadDeviceLayout(ArtemisDevice device)
    {
        _worker.Run(() =>
        {
            ILayoutProvider? provider = _getLayoutProviders().FirstOrDefault(p => p.IsMatch(device));
            if (provider == null)
                _logger.Warning("Could not find a layout provider for type {LayoutType} of device {Device}", device.LayoutSelection.Type, device);

            ArtemisLayout? layout = provider?.GetDeviceLayout(device);
            if (layout != null && !layout.IsValid)
            {
                _logger.Warning("Got an invalid layout {Layout} from {LayoutProvider}", layout, provider!.GetType().FullName);
                layout = null;
            }

            try
            {
                if (layout == null)
                    device.ApplyLayout(null, false, false);
                else
                    provider?.ApplyLayout(device, layout);

                UpdateLeds();
            }
            catch (Exception e)
            {
                device.LayoutSelection.ErrorState = e.Message;
                _logger.Error(e, "Failed to apply device layout");
            }
        });
    }

    /// <inheritdoc />
    public IReadOnlyList<ArtemisOfflineDevice> GetOfflineDevices()
    {
        // Read without the worker so the UI isn't kept waiting, the device list is a snapshot
        HashSet<string> present = _deviceList.Select(d => d.Identifier).ToHashSet();
        return _deviceRepository.GetAll()
            .Where(d => !present.Contains(d.Id))
            .Select(d => new ArtemisOfflineDevice(d))
            .ToList();
    }

    /// <inheritdoc />
    public bool ForgetDevice(ArtemisOfflineDevice device)
    {
        bool forgotten = false;
        _worker.Run(() =>
        {
            if (_deviceList.Any(d => d.Identifier == device.Identifier))
                return;

            DeviceEntity? deviceEntity = _deviceRepository.Get(device.Identifier);
            if (deviceEntity == null)
                return;

            _deviceRepository.Remove(deviceEntity);
            _logger.Information("Forgot the offline device {DeviceName} ({DeviceId})", device.Name ?? device.Identifier, device.Identifier);
            forgotten = true;
        });
        return forgotten;
    }

    /// <inheritdoc />
    public bool ForgetDevice(ArtemisDevice device)
    {
        bool forgotten = false;
        _worker.Run(() =>
        {
            if (!_deviceList.Contains(device) || device.RgbDevice.ConnectionState != DeviceConnectionState.Disconnected)
                return;

            // RGB.NET keeps a disconnected device in case it returns, it only removes it on request
            IRGBDeviceProvider? rgbDeviceProvider = _runningProviders.FirstOrDefault(p => p.Value == device.DeviceProvider && p.Key.Devices.Contains(device.RgbDevice)).Key;
            if (rgbDeviceProvider == null || !rgbDeviceProvider.Remove(device.RgbDevice))
                return;

            // RGB.NET reports the removal, the device is removed now instead so its settings can't be saved again in between
            SetDeviceState(device, ArtemisDeviceState.Offline, ConnectionChangeReason.Removed, null);
            UpdateProviderDevices(rgbDeviceProvider);
            _deviceRepository.Remove(device.DeviceEntity);
            _logger.Information("Forgot the disconnected device {DeviceName} ({DeviceId})", device.RgbDevice.DeviceInfo.DeviceName, device.Identifier);
            forgotten = true;
        });
        return forgotten;
    }

    /// <inheritdoc />
    public void EnableDevice(ArtemisDevice device)
    {
        _worker.Run(() =>
        {
            if (device.IsEnabled)
                return;

            device.IsEnabled = true;
            device.Save();
            _deviceRepository.Save(device.DeviceEntity);
            PublishDevices();
            AttachDevice(device);

            OnDeviceEnabled(new DeviceEventArgs(device));
            UpdateLeds();
        });
    }

    /// <inheritdoc />
    public void DisableDevice(ArtemisDevice device)
    {
        _worker.Run(() =>
        {
            if (!device.IsEnabled)
                return;

            DetachDevice(device);
            device.IsEnabled = false;
            device.Save();
            _deviceRepository.Save(device.DeviceEntity);
            PublishDevices();

            OnDeviceDisabled(new DeviceEventArgs(device));
            UpdateLeds();
        });
    }

    /// <inheritdoc />
    public void SaveDevice(ArtemisDevice artemisDevice)
    {
        _worker.Run(() =>
        {
            // A removed device may have come back as a new device that owns its settings now, or have been forgotten
            if (!_deviceList.Contains(artemisDevice))
            {
                _logger.Debug("Not saving {deviceName}, it was removed", artemisDevice.RgbDevice.DeviceInfo.DeviceName);
                return;
            }

            artemisDevice.Save();
            _deviceRepository.Save(artemisDevice.DeviceEntity);
            UpdateLeds();
        });
    }

    /// <inheritdoc />
    public void SaveDevices()
    {
        _worker.Run(() =>
        {
            foreach (ArtemisDevice artemisDevice in _deviceList)
                artemisDevice.Save();
            _deviceRepository.SaveRange(_deviceList.Select(d => d.DeviceEntity));
            UpdateLeds();
        });
    }

    /// <inheritdoc />
    public bool IsControlReleased => _controlReleased;

    /// <inheritdoc />
    public async Task ReleaseControlAsync()
    {
        await _controlSemaphore.WaitAsync();
        try
        {
            List<KeyValuePair<IRGBDeviceProvider, DeviceProvider>> providers = [];
            _worker.Run(() =>
            {
                // On the worker, so a provider that's added from now on sees it and releases its control too
                _controlReleased = true;
                providers.AddRange(_runningProviders);
            });

            _logger.Information("Releasing the control over the devices of {Count} device provider(s)", providers.Count);
            await Task.WhenAll(providers.Select(p => ReleaseProviderControlAsync(p.Value, p.Key)));
        }
        finally
        {
            _controlSemaphore.Release();
        }
    }

    /// <inheritdoc />
    public async Task ResumeControlAsync()
    {
        await _controlSemaphore.WaitAsync();
        try
        {
            List<KeyValuePair<IRGBDeviceProvider, DeviceProvider>> providers = [];
            _worker.Run(() =>
            {
                _controlReleased = false;
                providers.AddRange(_runningProviders);
            });

            _logger.Information("Taking back the control over the devices of {Count} device provider(s)", providers.Count);
            await Task.WhenAll(providers.Select(p => ResumeProviderControlAsync(p.Value, p.Key)));
        }
        finally
        {
            _controlSemaphore.Release();
        }
    }

    /// <inheritdoc />
    public async Task StopAllAsync(TimeSpan timeout)
    {
        List<KeyValuePair<IRGBDeviceProvider, DeviceProvider>> providers = [];
        _worker.Run(() => providers.AddRange(_runningProviders));
        if (providers.Count == 0)
            return;

        _logger.Information("Stopping {Count} device provider(s)", providers.Count);
        List<(DeviceProvider, IRGBDeviceProvider)> turningOff = providers.Where(p => p.Value.TurnOffLedsOnStop).Select(p => (p.Value, p.Key)).ToList();
        if (turningOff.Count > 0)
            await TurnOffLedsAsync(turningOff, TimeSpan.FromTicks(Math.Min(TurnOffTimeout.Ticks, timeout.Ticks / 2))).ConfigureAwait(false);

        foreach ((IRGBDeviceProvider rgbDeviceProvider, DeviceProvider deviceProvider) in providers)
        {
            UnfollowProvider(rgbDeviceProvider);
            _worker.Run(() => RemoveProviderDevices(deviceProvider, rgbDeviceProvider));
        }

        Task stopping = Task.WhenAll(providers.Select(p => StopDeviceProviderAsync(p.Key)));
        if (await Task.WhenAny(stopping, Task.Delay(timeout)).ConfigureAwait(false) != stopping)
            _logger.Warning("Not all device providers stopped within {Timeout}, the rest keep stopping in the background", timeout);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        RenderScale.RenderScaleMultiplierChanged -= RenderScaleOnRenderScaleMultiplierChanged;
        _worker.Dispose();
    }

    private async Task ReleaseProviderControlAsync(DeviceProvider deviceProvider, IRGBDeviceProvider rgbDeviceProvider)
    {
        try
        {
            await rgbDeviceProvider.ReleaseControlAsync();
            await deviceProvider.OnControlReleasedAsync();
            _logger.Information("Device provider {DeviceProvider} released the control over its devices", deviceProvider.GetType().Name);
        }
        catch (Exception e)
        {
            _logger.Error(e, "Device provider {DeviceProvider} failed to release the control over its devices", deviceProvider.GetType().Name);
        }
    }

    private async Task ResumeProviderControlAsync(DeviceProvider deviceProvider, IRGBDeviceProvider rgbDeviceProvider)
    {
        try
        {
            await deviceProvider.OnControlResumingAsync();
            await rgbDeviceProvider.ResumeControlAsync();
            _logger.Information("Device provider {DeviceProvider} took back the control over its devices", deviceProvider.GetType().Name);
        }
        catch (Exception e)
        {
            _logger.Error(e, "Device provider {DeviceProvider} failed to take back the control over its devices", deviceProvider.GetType().Name);
        }
    }

    // A provider that was added while the control is released releases it too, unless it was taken back in the meantime
    private async Task ReleaseAddedProviderControlAsync(DeviceProvider deviceProvider, IRGBDeviceProvider rgbDeviceProvider)
    {
        await _controlSemaphore.WaitAsync();
        try
        {
            if (_controlReleased && rgbDeviceProvider.State != ProviderState.Stopped)
                await ReleaseProviderControlAsync(deviceProvider, rgbDeviceProvider);
        }
        finally
        {
            _controlSemaphore.Release();
        }
    }

    // Follows the device changes of a provider, until the devices are added the changes are ignored
    private void FollowProvider(IRGBDeviceProvider rgbDeviceProvider)
    {
        rgbDeviceProvider.DevicesChanged += RgbDeviceProviderOnDevicesChanged;
        rgbDeviceProvider.DeviceConnectionChanged += RgbDeviceProviderOnDeviceConnectionChanged;
    }

    private void UnfollowProvider(IRGBDeviceProvider rgbDeviceProvider)
    {
        rgbDeviceProvider.DevicesChanged -= RgbDeviceProviderOnDevicesChanged;
        rgbDeviceProvider.DeviceConnectionChanged -= RgbDeviceProviderOnDeviceConnectionChanged;
    }

    // Runs on an RGB.NET thread, only post
    private void RgbDeviceProviderOnDevicesChanged(object? sender, DevicesChangedEventArgs e)
    {
        if (sender is IRGBDeviceProvider rgbDeviceProvider)
            _worker.Post(() => UpdateProviderDevices(rgbDeviceProvider));
    }

    // Runs on an RGB.NET thread, only post. RGB.NET raises these before the device changes of the same batch
    private void RgbDeviceProviderOnDeviceConnectionChanged(object? sender, DeviceConnectionChangedEventArgs e)
    {
        _worker.Post(() => UpdateDeviceState(e));
    }

    // Worker: a device of a provider connected, disconnected or was suspended. Nothing else changes: a device that isn't
    // connected stays attached, so it keeps its LEDs in profiles and shows the current frame when it returns
    private void UpdateDeviceState(DeviceConnectionChangedEventArgs e)
    {
        // A device that isn't added yet gets its state when it is
        ArtemisDevice? device = _deviceList.FirstOrDefault(d => ReferenceEquals(d.RgbDevice, e.Device));
        if (device != null)
            SetDeviceState(device, ArtemisDevice.GetState(e.NewState), e.Reason, e.Exception);
    }

    // Worker
    private void SetDeviceState(ArtemisDevice device, ArtemisDeviceState state, ConnectionChangeReason reason, Exception? exception)
    {
        ArtemisDeviceState? oldState = device.SetState(state, reason, exception);
        if (oldState == null)
            return;

        // Unplugging a device or stopping a provider is normal, failing writes aren't
        if (exception == null)
            _logger.Information("Device {deviceName} is {state} ({reason})", device.RgbDevice.DeviceInfo.DeviceName, state, reason);
        else
            _logger.Warning(exception, "Device {deviceName} is {state} ({reason})", device.RgbDevice.DeviceInfo.DeviceName, state, reason);
        OnDeviceStateChanged(new DeviceStateEventArgs(device, oldState.Value, state, reason, exception));
    }

    // Worker: the provider started, add the devices it has so far and follow its changes from now on
    private void AddProviderDevices(DeviceProvider deviceProvider, IRGBDeviceProvider rgbDeviceProvider)
    {
        List<ArtemisDevice> newDevices = [];
        List<IRGBDevice> rgbDevices = GetNewRgbDevices(rgbDeviceProvider);
        Dictionary<IRGBDevice, DeviceEntity> deviceEntities = FindDeviceEntities(rgbDevices, deviceProvider);
        List<ArtemisDevice> added = rgbDevices.Select(r => CreateDevice(r, deviceProvider, deviceEntities.GetValueOrDefault(r), newDevices)).ToList();
        PlaceNewDevices(newDevices, _deviceList.Concat(added));
        _runningProviders[rgbDeviceProvider] = deviceProvider;
        _deviceList = _deviceList.AddRange(added);
        PublishDevices();
        foreach (ArtemisDevice artemisDevice in added)
            AttachDevice(artemisDevice);

        if (_controlReleased)
            _ = Task.Run(() => ReleaseAddedProviderControlAsync(deviceProvider, rgbDeviceProvider));

        OnDeviceProviderAdded(new DeviceProviderEventArgs(deviceProvider, added));
        foreach (ArtemisDevice artemisDevice in added)
            OnDeviceAdded(new DeviceEventArgs(artemisDevice));
        UpdateLeds();
    }

    // Worker: the provider is stopping, remove all its devices
    private void RemoveProviderDevices(DeviceProvider deviceProvider, IRGBDeviceProvider? rgbDeviceProvider)
    {
        bool wasRunning = rgbDeviceProvider == null || _runningProviders.Remove(rgbDeviceProvider);
        List<ArtemisDevice> removed = _deviceList.Where(d => d.DeviceProvider.Id == deviceProvider.Id).ToList();
        // Removed already, like by StopAllAsync, or its devices were never added
        if (!wasRunning && removed.Count == 0)
            return;

        _logger.Verbose("[RemoveDeviceProvider] Removing {Count} device(s)", removed.Count);
        foreach (ArtemisDevice artemisDevice in removed)
        {
            DetachDevice(artemisDevice);
            SetDeviceState(artemisDevice, ArtemisDeviceState.Offline, ConnectionChangeReason.Removed, null);
        }

        _deviceList = _deviceList.RemoveRange(removed);
        PublishDevices();

        OnDeviceProviderRemoved(new DeviceProviderEventArgs(deviceProvider, removed));
        foreach (ArtemisDevice artemisDevice in removed)
            OnDeviceRemoved(new DeviceEventArgs(artemisDevice));
        UpdateLeds();
    }

    // Worker: the provider reported a change, bring its devices in line with what it has now. Several reports may have
    // been queued, the first one brings everything in line and the others find nothing to do
    private void UpdateProviderDevices(IRGBDeviceProvider rgbDeviceProvider)
    {
        // Not added yet, adding reads all devices, or already removed
        if (!_runningProviders.TryGetValue(rgbDeviceProvider, out DeviceProvider? deviceProvider))
            return;

        ImmutableArray<IRGBDevice> rgbDevices = rgbDeviceProvider.Devices;
        List<ArtemisDevice> removed = _deviceList.Where(d => d.DeviceProvider == deviceProvider && !rgbDevices.Any(r => ReferenceEquals(r, d.RgbDevice))).ToList();
        List<ArtemisDevice> added = [];
        List<ArtemisDevice> newDevices = [];
        List<ArtemisDevice> rebound = [];
        List<IRGBDevice> arrived = [];
        foreach (IRGBDevice rgbDevice in GetNewRgbDevices(rgbDeviceProvider))
        {
            // RGB.NET replaces a device with a new object when it comes back with different LEDs, the same device keeps
            // its Artemis device. A device of another model with the same ID is another device on the same slot
            ArtemisDevice? replaced = removed.FirstOrDefault(d => d.RgbDevice.Id == rgbDevice.Id && d.RgbDevice.DeviceInfo.Model == rgbDevice.DeviceInfo.Model);
            if (replaced != null)
            {
                removed.Remove(replaced);
                RebindDevice(replaced, rgbDevice);
                rebound.Add(replaced);
            }
            else
                arrived.Add(rgbDevice);
        }

        Dictionary<IRGBDevice, DeviceEntity> deviceEntities = FindDeviceEntities(arrived, deviceProvider);
        added.AddRange(arrived.Select(r => CreateDevice(r, deviceProvider, deviceEntities.GetValueOrDefault(r), newDevices)));

        PlaceNewDevices(newDevices, _deviceList.Except(removed).Concat(added));

        if (removed.Count == 0 && added.Count == 0 && rebound.Count == 0)
            return;

        // The surface detached the removed devices already, doing it again makes sure
        foreach (ArtemisDevice artemisDevice in removed)
            DetachDevice(artemisDevice);
        _deviceList = _deviceList.RemoveRange(removed).AddRange(added);
        PublishDevices();
        foreach (ArtemisDevice artemisDevice in added.Concat(rebound))
            AttachDevice(artemisDevice);

        foreach (ArtemisDevice artemisDevice in removed)
        {
            _logger.Debug("Device provider {deviceProvider} removed {deviceName}", deviceProvider.GetType().Name, artemisDevice.RgbDevice.DeviceInfo.DeviceName);
            OnDeviceRemoved(new DeviceEventArgs(artemisDevice));
        }

        foreach (ArtemisDevice artemisDevice in rebound)
        {
            // RGB.NET doesn't report a state for the new object, it starts like a new device
            SetDeviceState(artemisDevice, ArtemisDevice.GetState(artemisDevice.RgbDevice.ConnectionState), ConnectionChangeReason.Rebound, null);
            artemisDevice.OnRgbDeviceChanged();
        }

        foreach (ArtemisDevice artemisDevice in added)
            OnDeviceAdded(new DeviceEventArgs(artemisDevice));
        UpdateLeds();
    }

    // Worker: the devices of the provider that don't have an Artemis device yet. A device its provider already removed is
    // on its way out
    private List<IRGBDevice> GetNewRgbDevices(IRGBDeviceProvider rgbDeviceProvider)
    {
        return rgbDeviceProvider.Devices
            .Where(r => r.ConnectionState != DeviceConnectionState.Removed && !_deviceList.Any(d => ReferenceEquals(d.RgbDevice, r)))
            .ToList();
    }

    // Worker: a device without stored settings is added to newDevices
    private ArtemisDevice CreateDevice(IRGBDevice rgbDevice, DeviceProvider deviceProvider, DeviceEntity? deviceEntity, List<ArtemisDevice> newDevices)
    {
        ArtemisDevice device = GetArtemisDevice(rgbDevice, deviceProvider, deviceEntity, out bool isNew);
        if (isNew)
            newDevices.Add(device);

        // Everything needed to tell how a device is identified from a log: its device ID, the legacy IDs its settings
        // could have been stored under before RGB.NET 4 and the model RGB.NET reports
        IRGBDeviceInfo info = rgbDevice.DeviceInfo;
        _logger.Information("{DeviceProvider} added {DeviceName} ({Manufacturer} {Model}, {DeviceType}), device ID {DeviceId}, legacy IDs {LegacyIds}, {Settings} settings",
            deviceProvider.GetType().Name, info.DeviceName, info.Manufacturer, info.Model, info.DeviceType, device.Identifier, GetLegacyIdentifiers(rgbDevice, deviceProvider),
            isNew ? "new" : "stored");
        return device;
    }

    // Worker: devices seen for the first time are placed next to the others instead of on top of them at 0,0. Devices
    // that have stored settings keep their place, they are part of the surface the new ones are placed next to
    private void PlaceNewDevices(List<ArtemisDevice> newDevices, IEnumerable<ArtemisDevice> devices)
    {
        if (newDevices.Count == 0)
            return;

        List<ArtemisDevice> existingDevices = devices.Where(d => !newDevices.Contains(d)).ToList();
        SurfaceArrangement.GetDefaultArrangement(false).ArrangeNew(newDevices, existingDevices);
        foreach (ArtemisDevice artemisDevice in newDevices)
        {
            _logger.Debug("Placed new device {deviceName} at {X},{Y}", artemisDevice.RgbDevice.DeviceInfo.DeviceName, artemisDevice.X, artemisDevice.Y);
            artemisDevice.Save();
        }

        _deviceRepository.SaveRange(newDevices.Select(d => d.DeviceEntity));
    }

    // Worker: the device provider replaced the RGB.NET device of an Artemis device, the old one is detached already
    private void RebindDevice(ArtemisDevice device, IRGBDevice rgbDevice)
    {
        _logger.Debug("Device provider {deviceProvider} replaced {deviceName}", device.DeviceProvider.GetType().Name, rgbDevice.DeviceInfo.DeviceName);
        DetachDevice(device);
        device.Rebind(rgbDevice);
        _deviceRepository.Save(device.DeviceEntity);
        LoadDeviceLayout(device);
    }

    // Worker: attaches an enabled device to the surface, so it gets rendered and written. The surface manager samples the
    // enabled devices, so this comes after they were published, a device detaches before it no longer is
    private void AttachDevice(ArtemisDevice device)
    {
        // A device its provider already removed can't be attached anymore, the provider is on its way out
        if (!device.IsEnabled || device.RgbDevice.Surface != null || device.RgbDevice.ConnectionState == DeviceConnectionState.Removed)
            return;

        try
        {
            _renderService.Value.Surface.Attach(device.RgbDevice);
        }
        catch (InvalidOperationException e)
        {
            // Removed by its provider in the meantime, processing that removal comes next
            _logger.Debug(e, "Could not attach device {deviceName}", device.RgbDevice.DeviceInfo.DeviceName);
        }
    }

    // Worker: detaches a device from the surface, from then on it's no longer written
    private void DetachDevice(ArtemisDevice device)
    {
        _renderService.Value.Surface.Detach(device.RgbDevice);
    }

    // Worker: publishes new snapshots of the device lists
    private void PublishDevices()
    {
        _deviceList = _deviceList.Sort((a, b) => a.ZIndex - b.ZIndex);
        _devices = _deviceList;
        _enabledDevices = _deviceList.Where(d => d.IsEnabled).ToImmutableArray();
    }

    private ProviderStartResult StartDeviceProvider(IRGBDeviceProvider rgbDeviceProvider)
    {
        RGBSurface surface = _renderService.Value.Surface;
        if (surface.Providers.Contains(rgbDeviceProvider))
            surface.RemoveProvider(rgbDeviceProvider);

        // The surface starts the provider and detaches devices the provider removes. Artemis attaches the devices itself
        // once it knows which are enabled, and stops the provider itself when it's removed.
        try
        {
            return surface.AddProvider(rgbDeviceProvider, options =>
            {
                options.AttachDevices = false;
                options.OwnsProvider = false;
            });
        }
        catch
        {
            UnfollowProvider(rgbDeviceProvider);
            StopDeviceProvider(rgbDeviceProvider);
            throw;
        }
    }

    // A stopping provider drops colors that weren't written yet. Shows black on the attached devices of the providers for one
    // frame and waits until it was written, at most for the timeout. Disabled devices aren't attached and are left alone
    private async Task TurnOffLedsAsync(IReadOnlyList<(DeviceProvider DeviceProvider, IRGBDeviceProvider RgbDeviceProvider)> providers, TimeSpan timeout)
    {
        List<ArtemisDevice> devices = _devices.Where(d => d.RgbDevice.Surface != null && providers.Any(p => p.DeviceProvider == d.DeviceProvider)).ToList();
        if (devices.Count == 0)
            return;

        string names = string.Join(", ", providers.Select(p => p.DeviceProvider.GetType().Name));
        IRenderService renderService = _renderService.Value;
        using IDisposable overlay = renderService.AddOverlay(devices.SelectMany(d => d.Leds), SKColors.Black);
        try
        {
            renderService.Surface.Update(UpdateFlags.FlushLeds);
            using CancellationTokenSource cancellation = new(timeout);
            await Task.WhenAll(providers.Select(p => p.RgbDeviceProvider.WaitForPendingWritesAsync(cancellation.Token))).ConfigureAwait(false);
            _logger.Debug("Turned off the LEDs of {DeviceProviders}", names);
        }
        catch (OperationCanceledException)
        {
            _logger.Warning("The LEDs of {DeviceProviders} weren't turned off within {Timeout}", names, timeout);
        }
        catch (Exception e)
        {
            // Like when a provider is disabled from within a frame, a frame can't be rendered then
            _logger.Warning(e, "Failed to turn off the LEDs of {DeviceProviders}", names);
        }
    }

    private void StopDeviceProvider(IRGBDeviceProvider rgbDeviceProvider)
    {
        // On the thread pool, so a caller on the UI thread can't deadlock the wait
        Task.Run(() => StopDeviceProviderAsync(rgbDeviceProvider)).GetAwaiter().GetResult();
    }

    // Stopping a provider that's stopped already does nothing
    private async Task StopDeviceProviderAsync(IRGBDeviceProvider rgbDeviceProvider)
    {
        try
        {
            _renderService.Value.Surface.RemoveProvider(rgbDeviceProvider);
            await rgbDeviceProvider.StopAsync().ConfigureAwait(false);
        }
        catch (Exception e)
        {
            _logger.Warning(e, "Failed to stop device provider {deviceProvider}", rgbDeviceProvider.Name);
        }
    }

    /// <summary>
    ///     Gets whether a problem the RGB.NET provider reported when starting fails enabling the device provider. Only problems
    ///     of the provider itself that retrying can't fix do: a missing SDK or denied access. For anything else, like a vendor
    ///     service that isn't running, the feature stays enabled while RGB.NET keeps trying. An invalid configuration doesn't
    ///     fail it either: RGB.NET only skips the invalid definitions and loads the others, options it can't use at all make
    ///     creating the RGB.NET provider throw.
    /// </summary>
    internal static bool FailsDeviceProvider(ProviderProblem problem)
    {
        return problem.Device == null && problem.Kind is ProviderProblemKind.SdkNotFound or ProviderProblemKind.AccessDenied;
    }

    private static ArtemisPluginException CreateStartException(ProviderStartResult startResult)
    {
        if (startResult.Problems.IsEmpty)
            return new ArtemisPluginException($"RGB.NET provider failed to start, its state is {startResult.State}");

        string message = "RGB.NET provider failed to start: " + string.Join(", ", startResult.Problems.Select(p => p.Message));
        List<Exception> exceptions = startResult.Problems.Where(p => p.Exception != null).Select(p => p.Exception!).ToList();
        return exceptions.Count switch
        {
            0 => new ArtemisPluginException(message),
            1 => new ArtemisPluginException(message, exceptions[0]),
            _ => new ArtemisPluginException(message, new AggregateException(exceptions))
        };
    }

    private ArtemisDevice GetArtemisDevice(IRGBDevice rgbDevice, DeviceProvider deviceProvider, DeviceEntity? deviceEntity, out bool isNew)
    {
        ArtemisDevice device;
        isNew = deviceEntity == null;
        if (deviceEntity != null)
        {
            device = new ArtemisDevice(rgbDevice, deviceProvider, deviceEntity);
            // Stores when the device was last seen
            _deviceRepository.Save(deviceEntity);
        }
        // Fall back on creating a new device
        else
        {
            _logger.Information("No device config found for {DeviceInfo}, device ID: {DeviceId}. Adding a new entry", rgbDevice.DeviceInfo, rgbDevice.Id);
            device = new ArtemisDevice(rgbDevice, deviceProvider);
            _deviceRepository.Add(device.DeviceEntity);
        }

        LoadDeviceLayout(device);
        return device;
    }

    // Worker: finds the stored settings of devices that just arrived, taking over settings stored before RGB.NET 4 where
    // possible. All devices get the settings stored under their own identifiers first, so which settings are left to match
    // by model doesn't depend on the order the devices arrived in
    private Dictionary<IRGBDevice, DeviceEntity> FindDeviceEntities(List<IRGBDevice> rgbDevices, DeviceProvider deviceProvider)
    {
        Dictionary<IRGBDevice, DeviceEntity> deviceEntities = new(ReferenceEqualityComparer.Instance);
        foreach (IRGBDevice rgbDevice in rgbDevices)
        {
            DeviceEntity? deviceEntity = _deviceRepository.Get(rgbDevice.Id.ToString());
            if (deviceEntity != null && deviceEntity.Model != null && deviceEntity.Model != rgbDevice.DeviceInfo.Model)
                deviceEntity = SwapDeviceOnSlot(deviceEntity, rgbDevice);
            if (deviceEntity != null)
                deviceEntities[rgbDevice] = deviceEntity;
        }

        foreach (IRGBDevice rgbDevice in rgbDevices.Where(r => !deviceEntities.ContainsKey(r)))
        {
            DeviceEntity? deviceEntity = ClaimLegacyDevice(rgbDevice, deviceProvider);
            if (deviceEntity != null)
                deviceEntities[rgbDevice] = deviceEntity;
        }

        ClaimLegacyDevicesByModel(rgbDevices.Where(r => !deviceEntities.ContainsKey(r)).ToList(), deviceProvider, deviceEntities);
        return deviceEntities;
    }

    // Worker: some providers identify devices by the slot they're connected to (Logitech, Razer, SteelSeries, MSI, Cooler
    // Master), a device of another model on the same slot gets the same device ID. The settings of the other model are kept
    // apart under the device ID and that model, where they wait for that model to come back, and the device gets the
    // settings kept apart for its own model, if there are any
    private DeviceEntity? SwapDeviceOnSlot(DeviceEntity deviceEntity, IRGBDevice rgbDevice)
    {
        string deviceIdentifier = rgbDevice.Id.ToString();
        string otherModel = deviceEntity.Model!;
        string keptApartIdentifier = GetSlotIdentifier(deviceIdentifier, otherModel);

        // Settings kept apart for the other model are older than the ones it has on the slot now
        DeviceEntity? stale = _deviceRepository.Get(keptApartIdentifier);
        if (stale != null)
            _deviceRepository.Remove(stale);
        _deviceRepository.ChangeId(deviceEntity, keptApartIdentifier);
        _logger.Information("{DeviceName} has the device ID {DeviceId} of the stored {OtherModel}, keeping the settings of the {OtherModel} apart",
            rgbDevice.DeviceInfo.DeviceName, deviceIdentifier, otherModel, otherModel);

        DeviceEntity? keptApart = _deviceRepository.Get(GetSlotIdentifier(deviceIdentifier, rgbDevice.DeviceInfo.Model));
        if (keptApart == null)
            return null;

        _deviceRepository.ChangeId(keptApart, deviceIdentifier);
        _logger.Information("{DeviceName} got back the settings kept apart for its model under {DeviceId}", rgbDevice.DeviceInfo.DeviceName, deviceIdentifier);
        return keptApart;
    }

    // A device ID can't contain control characters, so the identifier of settings kept apart is never a device ID
    private static string GetSlotIdentifier(string deviceIdentifier, string model)
    {
        return $"{deviceIdentifier}\u001F{model}";
    }

    // Worker: moves the settings a device was stored under before RGB.NET 4 to its device ID. Only the device provider's own
    // devices stored under exactly one of the legacy identifiers qualify: the one Artemis built, then those of the provider
    private DeviceEntity? ClaimLegacyDevice(IRGBDevice rgbDevice, DeviceProvider deviceProvider)
    {
        string pluginGuid = deviceProvider.Plugin.Guid.ToString();
        foreach (string legacyIdentifier in GetLegacyIdentifiers(rgbDevice, deviceProvider))
        {
            DeviceEntity? deviceEntity = _deviceRepository.Get(legacyIdentifier);
            if (deviceEntity is not {IdKind: DeviceIdKind.Legacy} || deviceEntity.DeviceProvider != pluginGuid)
                continue;

            string deviceIdentifier = rgbDevice.Id.ToString();
            _deviceRepository.ChangeToDeviceId(deviceEntity, deviceIdentifier);
            _logger.Information("Moved the settings of {DeviceName} from its legacy ID {LegacyId} to {DeviceId}", rgbDevice.DeviceInfo.DeviceName, legacyIdentifier, deviceIdentifier);
            return deviceEntity;
        }

        return null;
    }

    // Worker: devices whose name changed since their settings were stored before RGB.NET 4 can still be recognized by their
    // manufacturer, model and type, which end the legacy identifier. Identical devices are told apart by the number RGB.NET
    // adds to the names of the second and later ones, but only while there are as many of them as stored devices of the
    // model; otherwise they are left alone rather than mixed up
    private void ClaimLegacyDevicesByModel(List<IRGBDevice> rgbDevices, DeviceProvider deviceProvider, Dictionary<IRGBDevice, DeviceEntity> deviceEntities)
    {
        if (rgbDevices.Count == 0)
            return;

        string pluginGuid = deviceProvider.Plugin.Guid.ToString();
        List<DeviceEntity> legacyDeviceEntities = _deviceRepository.GetAll().Where(d => d.IdKind == DeviceIdKind.Legacy && d.DeviceProvider == pluginGuid).ToList();
        foreach (IGrouping<(string Manufacturer, string Model, RGBDeviceType DeviceType), IRGBDevice> model in rgbDevices.GroupBy(r => (r.DeviceInfo.Manufacturer, r.DeviceInfo.Model, r.DeviceInfo.DeviceType)))
        {
            string suffix = $"-{model.Key.Manufacturer}-{model.Key.Model}-{model.Key.DeviceType}";
            List<DeviceEntity> candidates = legacyDeviceEntities.Where(d => d.Id.EndsWith(suffix, StringComparison.Ordinal)).ToList();
            if (candidates.Count == 0)
                continue;

            if (candidates.Count != model.Count())
            {
                _logger.Information("Not taking over the settings of {LegacyCount} stored {Model} device(s) for {Count} present one(s), it's not clear which is which: {LegacyIds}",
                    candidates.Count, model.Key.Model, model.Count(), candidates.Select(c => c.Id));
                continue;
            }

            // OrderBy is stable, devices without a number in their name keep the order the device provider found them in
            List<IRGBDevice> orderedDevices = model.OrderBy(r => GetNameOrdinal(r.DeviceInfo.DeviceName)).ToList();
            List<DeviceEntity> orderedCandidates = candidates.OrderBy(c => GetNameOrdinal(c.Id[..^suffix.Length])).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
            for (int i = 0; i < orderedDevices.Count; i++)
            {
                IRGBDevice rgbDevice = orderedDevices[i];
                DeviceEntity deviceEntity = orderedCandidates[i];
                string legacyIdentifier = deviceEntity.Id;
                string deviceIdentifier = rgbDevice.Id.ToString();
                _deviceRepository.ChangeToDeviceId(deviceEntity, deviceIdentifier);
                _logger.Information("Moved the settings of {DeviceName} from the legacy ID {LegacyId} of the same model to {DeviceId}", rgbDevice.DeviceInfo.DeviceName, legacyIdentifier, deviceIdentifier);
                deviceEntities[rgbDevice] = deviceEntity;
            }
        }
    }

    // RGB.NET names identical devices "Manufacturer Model", "Manufacturer Model (2)", "Manufacturer Model (3)" and so on
    private static int GetNameOrdinal(string deviceName)
    {
        Match match = NameOrdinalRegex().Match(deviceName);
        return match.Success && int.TryParse(match.Groups[1].ValueSpan, out int ordinal) ? ordinal : 1;
    }

    [GeneratedRegex(@" \((\d+)\)$")]
    private static partial Regex NameOrdinalRegex();

    private IEnumerable<string> GetLegacyIdentifiers(IRGBDevice rgbDevice, DeviceProvider deviceProvider)
    {
        List<string> legacyIdentifiers = [rgbDevice.GetLegacyDeviceIdentifier()];
        try
        {
            legacyIdentifiers.AddRange(deviceProvider.GetLegacyIdentifiers(rgbDevice).Where(i => !string.IsNullOrEmpty(i)));
        }
        catch (Exception e)
        {
            // Without them the device starts out with new settings, nothing worse
            _logger.Warning(e, "Device provider {DeviceProvider} failed to provide the legacy identifiers of {DeviceName}", deviceProvider.GetType().Name, rgbDevice.DeviceInfo.DeviceName);
        }

        return legacyIdentifiers.Distinct();
    }

    private void BlinkDevice(ArtemisDevice device)
    {
        IRenderService renderService = _renderService.Value;

        // Six times white for 200ms, with 200ms in between
        Task.Run(async () =>
        {
            for (int blink = 0; blink < 6; blink++)
            {
                if (blink > 0)
                    await Task.Delay(200);

                using (renderService.AddOverlay(device.Leds, SKColors.White))
                    await Task.Delay(200);
            }
        });
    }

    // Worker
    private void CalculateRenderProperties()
    {
        foreach (ArtemisDevice artemisDevice in _deviceList)
            artemisDevice.CalculateRenderProperties();
        UpdateLeds();
    }

    // Worker
    private void UpdateLeds()
    {
        OnLedsChanged();
    }

    private void RenderScaleOnRenderScaleMultiplierChanged(object? sender, EventArgs e)
    {
        _worker.Post(CalculateRenderProperties);
    }

    #region Events

    /// <inheritdoc />
    public event EventHandler<DeviceEventArgs>? DeviceAdded;

    /// <inheritdoc />
    public event EventHandler<DeviceEventArgs>? DeviceRemoved;

    /// <inheritdoc />
    public event EventHandler<DeviceEventArgs>? DeviceEnabled;

    /// <inheritdoc />
    public event EventHandler<DeviceEventArgs>? DeviceDisabled;

    /// <inheritdoc />
    public event EventHandler<DeviceStateEventArgs>? DeviceStateChanged;

    /// <inheritdoc />
    public event EventHandler<DeviceProviderEventArgs>? DeviceProviderAdded;

    /// <inheritdoc />
    public event EventHandler<DeviceProviderEventArgs>? DeviceProviderRemoved;

    /// <inheritdoc />
    public event EventHandler? LedsChanged;

    protected virtual void OnDeviceAdded(DeviceEventArgs e)
    {
        DeviceAdded?.Invoke(this, e);
    }

    protected virtual void OnDeviceRemoved(DeviceEventArgs e)
    {
        DeviceRemoved?.Invoke(this, e);
    }

    protected virtual void OnDeviceEnabled(DeviceEventArgs e)
    {
        DeviceEnabled?.Invoke(this, e);
    }

    protected virtual void OnDeviceDisabled(DeviceEventArgs e)
    {
        DeviceDisabled?.Invoke(this, e);
    }

    protected virtual void OnDeviceStateChanged(DeviceStateEventArgs e)
    {
        DeviceStateChanged?.Invoke(this, e);
    }

    protected virtual void OnDeviceProviderAdded(DeviceProviderEventArgs e)
    {
        DeviceProviderAdded?.Invoke(this, e);
    }

    protected virtual void OnDeviceProviderRemoved(DeviceProviderEventArgs e)
    {
        DeviceProviderRemoved?.Invoke(this, e);
    }

    protected virtual void OnLedsChanged()
    {
        LedsChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion
}
