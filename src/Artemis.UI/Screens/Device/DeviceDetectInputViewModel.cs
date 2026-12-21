using System;
using System.Linq;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Services;
using Artemis.UI.Shared.Services.Builders;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using ReactiveUI;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.UI.Screens.Device;

public class DeviceDetectInputViewModel : ContentDialogViewModelBase
{
    private readonly IInputService _inputService;
    private readonly INotificationService _notificationService;

    public DeviceDetectInputViewModel(ArtemisDevice device, IInputService inputService, INotificationService notificationService, IRenderService renderService)
    {
        _inputService = inputService;
        _notificationService = notificationService;
        Device = device;

        this.WhenActivated(disposables =>
        {
            // Light the device up yellow while the dialog is open
            renderService.AddOverlay(Device.Leds, SKColors.Yellow).DisposeWith(disposables);

            _inputService.IdentifyDevice(device);
            Observable.FromEventPattern(x => _inputService.DeviceIdentified += x, x => _inputService.DeviceIdentified -= x)
                .Subscribe(_ => InputServiceOnDeviceIdentified())
                .DisposeWith(disposables);

            Disposable.Create(() =>
            {
                _inputService.StopIdentify();
            }).DisposeWith(disposables);
        });
    }

    public ArtemisDevice Device { get; }
    public bool IsMouse => Device.RgbDevice.DeviceInfo.DeviceType == RGBDeviceType.Mouse;

    public bool MadeChanges { get; set; }

    private void InputServiceOnDeviceIdentified()
    {
        Dispatcher.UIThread.Post(() =>
        {
            ContentDialog?.Hide(FAContentDialogResult.Primary);
            _notificationService.CreateNotification()
                .WithMessage($"{Device.RgbDevice.DeviceInfo.DeviceName} identified 😁")
                .WithSeverity(NotificationSeverity.Success)
                .Show();
        });
    }
}