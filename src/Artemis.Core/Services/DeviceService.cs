using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Artemis.Core.DeviceProviders;
using Artemis.Core.Providers;
using Artemis.Core.Services.Models;
using Artemis.Storage.Entities.Surface;
using Artemis.Storage.Repositories.Interfaces;
using RGB.NET.Core;
using Serilog;
using SkiaSharp;

namespace Artemis.Core.Services;

internal class DeviceService : IDeviceService
{
    private readonly ILogger _logger;
    private readonly IPluginManagementService _pluginManagementService;
    private readonly IDeviceRepository _deviceRepository;
    private readonly Lazy<IRenderService> _renderService;
    private readonly Func<List<ILayoutProvider>> _getLayoutProviders;
    private readonly List<ArtemisDevice> _enabledDevices = [];
    private readonly List<ArtemisDevice> _devices = [];
    private readonly List<DeviceProvider> _suspendedDeviceProviders = [];
    private readonly object _suspensionLock = new();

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

        SuspendedDeviceProviders = new ReadOnlyCollection<DeviceProvider>(_suspendedDeviceProviders);
        EnabledDevices = new ReadOnlyCollection<ArtemisDevice>(_enabledDevices);
        Devices = new ReadOnlyCollection<ArtemisDevice>(_devices);

        RenderScale.RenderScaleMultiplierChanged += RenderScaleOnRenderScaleMultiplierChanged;
    }

    public IReadOnlyCollection<DeviceProvider> SuspendedDeviceProviders { get; }
    public IReadOnlyCollection<ArtemisDevice> EnabledDevices { get; }
    public IReadOnlyCollection<ArtemisDevice> Devices { get; }

    /// <inheritdoc />
    public void IdentifyDevice(ArtemisDevice device)
    {
        BlinkDevice(device);
    }

    /// <summary>
    ///     Starts the RGB.NET provider of the given device provider and adds its devices. Called by the
    ///     <see cref="DeviceProvider" /> base class when the feature is enabled.
    /// </summary>
    internal void AddDeviceProvider(DeviceProvider deviceProvider)
    {
        _logger.Verbose("[AddDeviceProvider] Adding {DeviceProvider}", deviceProvider.GetType().Name);
        IRGBDeviceProvider rgbDeviceProvider = deviceProvider.RgbDeviceProvider
                                               ?? throw new ArtemisPluginException($"Device provider {deviceProvider.GetType().Name} has no RGB.NET provider");

        try
        {
            // Can't see why this would happen, RgbService used to do this though
            List<ArtemisDevice> toRemove = _devices.Where(a => a.DeviceProvider.Id == deviceProvider.Id).ToList();
            _logger.Verbose("[AddDeviceProvider] Removing {Count} old device(s)", toRemove.Count);
            foreach (ArtemisDevice device in toRemove)
            {
                _devices.Remove(device);
                _enabledDevices.Remove(device);
                OnDeviceRemoved(new DeviceEventArgs(device));
            }

            _logger.Verbose("[AddDeviceProvider] Starting device provider");
            ProviderStartResult startResult = StartDeviceProvider(rgbDeviceProvider);
            deviceProvider.StartProblems = startResult.Problems;
            if (startResult.Problems.Any(FailsDeviceProvider))
            {
                StopDeviceProvider(rgbDeviceProvider);
                throw CreateStartException(startResult);
            }

            // Problems that didn't keep the provider from starting, like a single device that failed to load or a service
            // that isn't running yet
            foreach (ProviderProblem problem in startResult.Problems)
                _logger.Warning(problem.Exception, "Device provider {deviceProvider} reported a problem: {problem}", deviceProvider.GetType().Name, problem.Message);

            _logger.Verbose("[AddDeviceProvider] Attaching devices of device provider");

            if (startResult.State != ProviderState.Ready)
            {
                _logger.Warning("Device provider {deviceProvider} isn't available yet ({state}), RGB.NET keeps trying to connect", deviceProvider.GetType().Name, startResult.State);
                if (!rgbDeviceProvider.Devices.Any())
                    return;
            }
            else if (!rgbDeviceProvider.Devices.Any())
            {
                _logger.Warning("Device provider {deviceProvider} has no devices", deviceProvider.GetType().Name);
                return;
            }

            List<ArtemisDevice> addedDevices = [];
            foreach (IRGBDevice rgbDevice in rgbDeviceProvider.Devices)
            {
                ArtemisDevice artemisDevice = GetArtemisDevice(rgbDevice, deviceProvider);
                addedDevices.Add(artemisDevice);
                _devices.Add(artemisDevice);
                if (artemisDevice.IsEnabled)
                    _enabledDevices.Add(artemisDevice);

                _logger.Debug("Device provider {deviceProvider} added {deviceName}", deviceProvider.GetType().Name, rgbDevice.DeviceInfo.DeviceName);
            }

            _devices.Sort((a, b) => a.ZIndex - b.ZIndex);
            _enabledDevices.Sort((a, b) => a.ZIndex - b.ZIndex);

            OnDeviceProviderAdded(new DeviceProviderEventArgs(deviceProvider, addedDevices));
            foreach (ArtemisDevice artemisDevice in addedDevices)
                OnDeviceAdded(new DeviceEventArgs(artemisDevice));

            UpdateLeds();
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
    internal void RemoveDeviceProvider(DeviceProvider deviceProvider)
    {
        _logger.Verbose("[RemoveDeviceProvider] Pausing rendering to remove {DeviceProvider}", deviceProvider.GetType().Name);
        List<ArtemisDevice> toRemove = _devices.Where(a => a.DeviceProvider.Id == deviceProvider.Id).ToList();

        try
        {
            _logger.Verbose("[RemoveDeviceProvider] Removing {Count} old device(s)", toRemove.Count);
            foreach (ArtemisDevice device in toRemove)
            {
                _devices.Remove(device);
                _enabledDevices.Remove(device);
            }

            _devices.Sort((a, b) => a.ZIndex - b.ZIndex);

            OnDeviceProviderRemoved(new DeviceProviderEventArgs(deviceProvider, toRemove));
            foreach (ArtemisDevice artemisDevice in toRemove)
                OnDeviceRemoved(new DeviceEventArgs(artemisDevice));

            UpdateLeds();

            _logger.Verbose("[RemoveDeviceProvider] Stopping device provider");
            if (deviceProvider.RgbDeviceProvider != null)
                StopDeviceProvider(deviceProvider.RgbDeviceProvider);
        }
        catch (Exception e)
        {
            _logger.Error(e, "Exception during device removal for device provider {deviceProvider}", deviceProvider.GetType().Name);
            throw;
        }
    }

    /// <param name="leftHanded"></param>
    /// <inheritdoc />
    public void AutoArrangeDevices(bool leftHanded)
    {
        SurfaceArrangement surfaceArrangement = SurfaceArrangement.GetDefaultArrangement(leftHanded);
        surfaceArrangement.Arrange(_devices);
        foreach (ArtemisDevice artemisDevice in _devices)
            artemisDevice.ApplyDefaultCategories();

        SaveDevices();
    }

    /// <inheritdoc />
    public void LoadDeviceLayout(ArtemisDevice device)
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
    }

    /// <inheritdoc />
    public void EnableDevice(ArtemisDevice device)
    {
        if (device.IsEnabled)
            return;

        _enabledDevices.Add(device);
        device.IsEnabled = true;
        device.Save();
        _deviceRepository.Save(device.DeviceEntity);

        OnDeviceEnabled(new DeviceEventArgs(device));
        UpdateLeds();
    }

    /// <inheritdoc />
    public void DisableDevice(ArtemisDevice device)
    {
        if (!device.IsEnabled)
            return;

        _enabledDevices.Remove(device);
        device.IsEnabled = false;
        device.Save();
        _deviceRepository.Save(device.DeviceEntity);

        OnDeviceDisabled(new DeviceEventArgs(device));
        UpdateLeds();
    }

    /// <inheritdoc />
    public void SaveDevice(ArtemisDevice artemisDevice)
    {
        artemisDevice.Save();
        _deviceRepository.Save(artemisDevice.DeviceEntity);
        UpdateLeds();
    }

    /// <inheritdoc />
    public void SaveDevices()
    {
        foreach (ArtemisDevice artemisDevice in _devices)
            artemisDevice.Save();
        _deviceRepository.SaveRange(_devices.Select(d => d.DeviceEntity));
        UpdateLeds();
    }

    /// <inheritdoc />
    public void SuspendDeviceProviders()
    {
        lock (_suspensionLock)
        {
            _logger.Information("Suspending all device providers");

            bool wasPaused = _renderService.Value.IsPaused;
            try
            {
                _renderService.Value.IsPaused = true;
                foreach (DeviceProvider deviceProvider in _pluginManagementService.GetFeaturesOfType<DeviceProvider>().Where(d => d.SuspendSupported))
                    SuspendDeviceProvider(deviceProvider);
            }
            finally
            {
                _renderService.Value.IsPaused = wasPaused;
            }
        }
    }

    /// <inheritdoc />
    public void ResumeDeviceProviders()
    {
        lock (_suspensionLock)
        {
            _logger.Information("Resuming all device providers");

            bool wasPaused = _renderService.Value.IsPaused;
            try
            {
                _renderService.Value.IsPaused = true;
                foreach (DeviceProvider deviceProvider in _suspendedDeviceProviders.ToList())
                    ResumeDeviceProvider(deviceProvider);
            }
            finally
            {
                _renderService.Value.IsPaused = wasPaused;
            }
        }
    }

    private void SuspendDeviceProvider(DeviceProvider deviceProvider)
    {
        if (_suspendedDeviceProviders.Contains(deviceProvider))
        {
            _logger.Warning("Device provider {DeviceProvider} is already suspended", deviceProvider.Info.Name);
            return;
        }

        try
        {
            _pluginManagementService.DisablePluginFeature(deviceProvider, false);
            deviceProvider.Suspend();
            _suspendedDeviceProviders.Add(deviceProvider);
            _logger.Information("Device provider {DeviceProvider} suspended", deviceProvider.Info.Name);
        }
        catch (Exception e)
        {
            _logger.Error(e, "Device provider {DeviceProvider} failed to suspend", deviceProvider.Info.Name);
        }
    }

    private void ResumeDeviceProvider(DeviceProvider deviceProvider)
    {
        try
        {
            _pluginManagementService.EnablePluginFeature(deviceProvider, false, true);
            _suspendedDeviceProviders.Remove(deviceProvider);
            _logger.Information("Device provider {DeviceProvider} resumed", deviceProvider.Info.Name);
        }
        catch (Exception e)
        {
            _logger.Error(e, "Device provider {DeviceProvider} failed to resume", deviceProvider.Info.Name);
        }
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
            StopDeviceProvider(rgbDeviceProvider);
            throw;
        }
    }

    private void StopDeviceProvider(IRGBDeviceProvider rgbDeviceProvider)
    {
        try
        {
            _renderService.Value.Surface.RemoveProvider(rgbDeviceProvider);
            // On the thread pool, so a caller on the UI thread can't deadlock the wait
            Task.Run(() => rgbDeviceProvider.StopAsync()).GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            _logger.Warning(e, "Failed to stop device provider {deviceProvider}", rgbDeviceProvider.Name);
        }
    }

    /// <summary>
    ///     Gets whether a problem the RGB.NET provider reported when starting fails enabling the device provider. Only problems
    ///     of the provider itself that retrying can't fix do: a missing SDK, denied access or an invalid configuration. For
    ///     anything else, like a vendor service that isn't running, the feature stays enabled while RGB.NET keeps trying.
    /// </summary>
    internal static bool FailsDeviceProvider(ProviderProblem problem)
    {
        return problem.Device == null && problem.Kind is ProviderProblemKind.SdkNotFound or ProviderProblemKind.AccessDenied or ProviderProblemKind.InvalidConfiguration;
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

    private ArtemisDevice GetArtemisDevice(IRGBDevice rgbDevice, DeviceProvider deviceProvider)
    {
        string deviceIdentifier = rgbDevice.GetDeviceIdentifier();
        DeviceEntity? deviceEntity = _deviceRepository.Get(deviceIdentifier);

        ArtemisDevice device;
        if (deviceEntity != null)
            device = new ArtemisDevice(rgbDevice, deviceProvider, deviceEntity);
        // Fall back on creating a new device
        else
        {
            _logger.Information("No device config found for {DeviceInfo}, device hash: {DeviceHashCode}. Adding a new entry", rgbDevice.DeviceInfo, deviceIdentifier);
            device = new ArtemisDevice(rgbDevice, deviceProvider);
            _deviceRepository.Add(device.DeviceEntity);
        }

        LoadDeviceLayout(device);
        return device;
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

    private void CalculateRenderProperties()
    {
        foreach (ArtemisDevice artemisDevice in Devices)
            artemisDevice.CalculateRenderProperties();
        UpdateLeds();
    }

    private void UpdateLeds()
    {
        OnLedsChanged();
    }

    private void RenderScaleOnRenderScaleMultiplierChanged(object? sender, EventArgs e)
    {
        CalculateRenderProperties();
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