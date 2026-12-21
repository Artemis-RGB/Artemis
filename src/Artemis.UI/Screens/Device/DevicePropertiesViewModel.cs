using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.DryIoc.Factories;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Utilities;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.UI.Screens.Device;

public partial class DevicePropertiesViewModel : DialogViewModelBase<object>
{
    private readonly IDeviceVmFactory _deviceVmFactory;
    [Notify] private ArtemisDevice _device;
    [Notify] private ActivatableViewModelBase? _selectedTab;
    [Notify] private DeviceStateDescription? _stateDescription;
    [Notify] private bool _isOffline;

    public DevicePropertiesViewModel(ArtemisDevice device, IRenderService renderService, IDeviceService deviceService, IDeviceVmFactory deviceVmFactory)
    {
        _deviceVmFactory = deviceVmFactory;
        _device = device;

        SelectedLeds = [];
        Tabs = [];

        AddTabs();
        UpdateState();
        this.WhenActivated(d =>
        {
            // Device events are raised on the device service's worker
            Observable.FromEventPattern<DeviceEventArgs>(x => deviceService.DeviceAdded += x, x => deviceService.DeviceAdded -= x)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(e => DeviceServiceOnDeviceAdded(e.EventArgs.Device))
                .DisposeWith(d);
            Observable.FromEventPattern<DeviceEventArgs>(x => deviceService.DeviceRemoved += x, x => deviceService.DeviceRemoved -= x)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(e => DeviceServiceOnDeviceRemoved(e.EventArgs.Device))
                .DisposeWith(d);
            Observable.FromEventPattern<DeviceStateEventArgs>(x => deviceService.DeviceStateChanged += x, x => deviceService.DeviceStateChanged -= x)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Where(e => e.EventArgs.Device == Device)
                .Subscribe(_ => UpdateState())
                .DisposeWith(d);
            // The device provider replaced the RGB.NET device, the LEDs the tabs show are gone
            this.WhenAnyValue(vm => vm.Device)
                .Select(current => Observable.FromEventPattern(x => current.RgbDeviceChanged += x, x => current.RgbDeviceChanged -= x))
                .Switch()
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => RecreateTabs())
                .DisposeWith(d);

            renderService.FrameRendering += RenderServiceOnFrameRendering;
            Disposable.Create(() => renderService.FrameRendering -= RenderServiceOnFrameRendering).DisposeWith(d);
        });

        ClearSelectedLeds = ReactiveCommand.Create(ExecuteClearSelectedLeds);
    }

    public ObservableCollection<ArtemisLed> SelectedLeds { get; }
    public ObservableCollection<ActivatableViewModelBase> Tabs { get; }
    public ReactiveCommand<Unit, Unit> ClearSelectedLeds { get; }

    private void DeviceServiceOnDeviceAdded(ArtemisDevice device)
    {
        // The device came back as a new device, for example after its device provider was restarted
        if (device == Device || device.Identifier != Device.Identifier)
            return;

        Device = device;
        RecreateTabs();
        UpdateState();
    }

    private void DeviceServiceOnDeviceRemoved(ArtemisDevice device)
    {
        // Keep showing it, its settings can be changed again once it's back
        if (device != Device)
            return;

        SelectedLeds.Clear();
        UpdateState();
    }

    private void UpdateState()
    {
        StateDescription = DeviceStateDescription.For(Device);
        IsOffline = Device.State == ArtemisDeviceState.Offline;
    }

    private void RecreateTabs()
    {
        string? selectedTab = SelectedTab?.DisplayName;

        SelectedLeds.Clear();
        Tabs.Clear();
        AddTabs();
        SelectedTab = Tabs.FirstOrDefault(t => t.DisplayName == selectedTab) ?? Tabs.FirstOrDefault();
    }

    private void AddTabs()
    {
        Tabs.Add(_deviceVmFactory.DeviceGeneralTabViewModel(Device));
        Tabs.Add(_deviceVmFactory.DeviceLayoutTabViewModel(Device));
        if (Device.DeviceType == RGBDeviceType.Keyboard)
            Tabs.Add(_deviceVmFactory.InputMappingsTabViewModel(Device, SelectedLeds));
        Tabs.Add(_deviceVmFactory.DeviceLedsTabViewModel(Device, SelectedLeds));
    }

    private void ExecuteClearSelectedLeds()
    {
        SelectedLeds.Clear();
    }

    private void RenderServiceOnFrameRendering(object? sender, FrameRenderingEventArgs e)
    {
        if (!SelectedLeds.Any())
            return;

        using SKPaint highlightPaint = new() {Color = SKColors.White};
        using SKPaint dimPaint = new() {Color = new SKColor(0, 0, 0, 192)};
        foreach (ArtemisLed artemisLed in Device.Leds)
            e.Canvas.DrawRect(artemisLed.AbsoluteRectangle, SelectedLeds.Contains(artemisLed) ? highlightPaint : dimPaint);
    }
}
