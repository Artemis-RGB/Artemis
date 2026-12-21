using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.DryIoc.Factories;
using Artemis.UI.Screens.Device;
using Artemis.UI.Shared.Routing;
using Artemis.UI.Shared.Services;
using Avalonia.Threading;
using DynamicData;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.Settings;

public partial class DevicesTabViewModel : RoutableScreen
{
    private readonly IDeviceVmFactory _deviceVmFactory;
    private readonly IDeviceService _deviceService;
    private readonly IPluginManagementService _pluginManagementService;
    private readonly IWindowService _windowService;
    private bool _confirmedDisable;
    [Notify] private bool _hasOfflineDevices;

    public DevicesTabViewModel(IDeviceService deviceService, IPluginManagementService pluginManagementService, IWindowService windowService, IDeviceVmFactory deviceVmFactory)
    {
        DisplayName = "Devices";

        _deviceService = deviceService;
        _pluginManagementService = pluginManagementService;
        _windowService = windowService;
        _deviceVmFactory = deviceVmFactory;

        Devices = [];
        OfflineDevices = [];
        ForgetOfflineDevice = ReactiveCommand.CreateFromTask<OfflineDeviceViewModel>(ExecuteForgetOfflineDevice);
        this.WhenActivated(disposables =>
        {
            GetDevices();
            LoadOfflineDevices();

            // Device events are raised on the thread that added or removed the device
            Observable.FromEventPattern<DeviceEventArgs>(x => _deviceService.DeviceAdded += x, x => _deviceService.DeviceAdded -= x)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(d => AddDevice(d.EventArgs.Device))
                .DisposeWith(disposables);
            Observable.FromEventPattern<DeviceEventArgs>(x => _deviceService.DeviceRemoved += x, x => _deviceService.DeviceRemoved -= x)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(d => RemoveDevice(d.EventArgs.Device))
                .DisposeWith(disposables);
            Observable.FromEventPattern<DeviceStateEventArgs>(x => _deviceService.DeviceStateChanged += x, x => _deviceService.DeviceStateChanged -= x)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(d => Devices.FirstOrDefault(vm => vm.Device == d.EventArgs.Device)?.UpdateState())
                .DisposeWith(disposables);

            // Devices that come and go change which stored devices are offline, a provider stopping removes all its devices at once
            Observable.Merge(
                    Observable.FromEventPattern<DeviceEventArgs>(x => _deviceService.DeviceAdded += x, x => _deviceService.DeviceAdded -= x).Select(_ => Unit.Default),
                    Observable.FromEventPattern<DeviceEventArgs>(x => _deviceService.DeviceRemoved += x, x => _deviceService.DeviceRemoved -= x).Select(_ => Unit.Default))
                .Throttle(TimeSpan.FromMilliseconds(250))
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => LoadOfflineDevices())
                .DisposeWith(disposables);
        });
    }

    public ObservableCollection<DeviceSettingsViewModel> Devices { get; }
    public ObservableCollection<OfflineDeviceViewModel> OfflineDevices { get; }
    public ReactiveCommand<OfflineDeviceViewModel, Unit> ForgetOfflineDevice { get; }

    public void RescanDevices()
    {
        _deviceService.RequestRescan();
    }

    public async Task<bool> ShowDeviceDisableDialog()
    {
        if (_confirmedDisable)
            return true;

        bool confirmed = await _windowService.ShowConfirmContentDialog(
            "Disabling device",
            "Disabling a device will cause it to stop updating. " +
            "\r\nSome SDKs will even go back to using manufacturer lighting (Artemis restart may be required)."
        );
        if (confirmed)
            _confirmedDisable = true;

        return confirmed;
    }

    private async void LoadOfflineDevices()
    {
        try
        {
            // Reads the database
            IReadOnlyList<ArtemisOfflineDevice> offlineDevices = await Task.Run(() => _deviceService.GetOfflineDevices());
            Dictionary<Guid, string> pluginNames = _pluginManagementService.GetAllPlugins().ToDictionary(p => p.Guid, p => p.Info.Name);

            OfflineDevices.Clear();
            OfflineDevices.AddRange(offlineDevices
                .OrderBy(d => d.IsLegacy)
                .ThenByDescending(d => d.LastSeen)
                .Select(d => new OfflineDeviceViewModel(d, d.PluginGuid != null ? pluginNames.GetValueOrDefault(d.PluginGuid.Value) : null, ForgetOfflineDevice)));
            HasOfflineDevices = OfflineDevices.Count > 0;
        }
        catch (Exception e)
        {
            _windowService.ShowExceptionDialog("Failed to load the offline devices", e);
        }
    }

    private async Task ExecuteForgetOfflineDevice(OfflineDeviceViewModel viewModel)
    {
        bool confirmed = await _windowService.ShowConfirmContentDialog(
            "Forget device",
            $"Artemis removes the settings of {viewModel.Name}: its position, layout, calibration and input mappings." +
            "\r\nIf the device comes back it's set up as a new device.",
            "Forget"
        );
        if (!confirmed)
            return;

        await Task.Run(() => _deviceService.ForgetDevice(viewModel.Device));
        LoadOfflineDevices();
    }

    private void GetDevices()
    {
        Devices.Clear();
        Dispatcher.UIThread.InvokeAsync(() => { Devices.AddRange(_deviceService.Devices.Select(d => _deviceVmFactory.DeviceSettingsViewModel(d, this))); }, DispatcherPriority.Background);
    }

    private void AddDevice(ArtemisDevice device)
    {
        // If the device was only enabled, don't add it
        if (Devices.Any(d => d.Device == device))
            return;

        Devices.Add(_deviceVmFactory.DeviceSettingsViewModel(device, this));
    }

    private void RemoveDevice(ArtemisDevice device)
    {
        // If the device was only disabled don't remove it
        if (_deviceService.Devices.Contains(device))
            return;

        DeviceSettingsViewModel? viewModel = Devices.FirstOrDefault(i => i.Device == device);
        if (viewModel != null)
            Devices.Remove(viewModel);
    }
}