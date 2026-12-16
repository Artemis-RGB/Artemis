using System.Reactive;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.DryIoc.Factories;
using Artemis.UI.Screens.Settings;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Services;
using Artemis.UI.Shared.Utilities;
using Avalonia.Threading;
using Humanizer;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using RGB.NET.Core;

namespace Artemis.UI.Screens.Device;

public partial class DeviceSettingsViewModel : ActivatableViewModelBase
{
    private readonly IDeviceService _deviceService;
    private readonly DevicesTabViewModel _devicesTabViewModel;
    private readonly IDeviceVmFactory _deviceVmFactory;
    private readonly IWindowService _windowService;
    [Notify] private bool _togglingDevice;
    [Notify] private DeviceStateDescription? _stateDescription;
    [Notify] private bool _canForget;

    public DeviceSettingsViewModel(ArtemisDevice device, DevicesTabViewModel devicesTabViewModel, IDeviceService deviceService, IWindowService windowService, IDeviceVmFactory deviceVmFactory)
    {
        _devicesTabViewModel = devicesTabViewModel;
        _deviceService = deviceService;
        _windowService = windowService;
        _deviceVmFactory = deviceVmFactory;
        Device = device;

        Type = Device.DeviceType.ToString().Humanize();
        Name = Device.RgbDevice.DeviceInfo.Model;
        Manufacturer = Device.RgbDevice.DeviceInfo.Manufacturer;

        DetectInput = ReactiveCommand.CreateFromTask(ExecuteDetectInput, this.WhenAnyValue(vm => vm.CanDetectInput));
        Forget = ReactiveCommand.CreateFromTask(ExecuteForget, this.WhenAnyValue(vm => vm.CanForget));
        UpdateState();
    }

    public ArtemisDevice Device { get; }

    public string Type { get; }
    public string Name { get; }
    public string Manufacturer { get; }

    public bool CanDetectInput => Device.DeviceType is RGBDeviceType.Keyboard or RGBDeviceType.Mouse;
    public ReactiveCommand<Unit, Unit> DetectInput { get; }
    public ReactiveCommand<Unit, Unit> Forget { get; }
    public string RescanHeader => $"Look for {Device.DeviceProvider.Info.Name} devices";

    public bool IsDeviceEnabled
    {
        get => Device.IsEnabled;
        set => Dispatcher.UIThread.InvokeAsync(async () => await UpdateIsDeviceEnabled(value));
    }

    /// <summary>
    ///     Updates the state shown for the device, call it on the UI thread
    /// </summary>
    public void UpdateState()
    {
        StateDescription = DeviceStateDescription.For(Device);
        // RGB.NET keeps disconnected devices in case they return, those can be forgotten right away
        CanForget = Device.State == ArtemisDeviceState.Disconnected;
    }

    public void RescanDeviceProvider()
    {
        _deviceService.RequestRescan(Device.DeviceProvider);
    }

    public void IdentifyDevice()
    {
        _deviceService.IdentifyDevice(Device);
    }

    public void OpenPluginDirectory()
    {
        Utilities.OpenFolder(Device.DeviceProvider.Plugin.Directory.FullName);
    }

    public async Task ViewProperties()
    {
        await _windowService.ShowDialogAsync(_deviceVmFactory.DevicePropertiesViewModel(Device));
    }

    private async Task ExecuteDetectInput()
    {
        if (!CanDetectInput)
            return;

        await _windowService.CreateContentDialog()
            .WithTitle($"{Device.RgbDevice.DeviceInfo.DeviceName} - Detect input")
            .WithViewModel(out DeviceDetectInputViewModel viewModel, Device)
            .WithCloseButtonText("Cancel")
            .ShowAsync();

        if (viewModel.MadeChanges)
            _deviceService.SaveDevice(Device);
    }

    private async Task ExecuteForget()
    {
        bool confirmed = await _windowService.ShowConfirmContentDialog(
            "Forget device",
            $"Artemis removes {Device.RgbDevice.DeviceInfo.DeviceName} and its settings: its position, layout, calibration and input mappings." +
            "\r\nIf the device comes back it's set up as a new device.",
            "Forget"
        );
        if (!confirmed)
            return;

        // The device service does this on its own thread and raises its events there
        if (!await Task.Run(() => _deviceService.ForgetDevice(Device)))
            UpdateState();
    }

    private async Task UpdateIsDeviceEnabled(bool value)
    {
        if (TogglingDevice)
            return;

        try
        {
            TogglingDevice = true;

            if (!value)
                value = !await _devicesTabViewModel.ShowDeviceDisableDialog();

            if (value)
                _deviceService.EnableDevice(Device);
            else
                _deviceService.DisableDevice(Device);

            this.RaisePropertyChanged(nameof(IsDeviceEnabled));
            SaveDevice();
        }
        finally
        {
            TogglingDevice = false;
        }
    }

    private void SaveDevice()
    {
        _deviceService.SaveDevice(Device);
    }
}