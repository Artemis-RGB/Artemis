using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.DryIoc.Factories;
using Artemis.UI.Extensions;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Routing;
using Artemis.UI.Shared.Services;
using Avalonia;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using SkiaSharp;

namespace Artemis.UI.Screens.SurfaceEditor;

public partial class SurfaceEditorViewModel : RoutableScreen, IMainScreenViewModel
{
    private readonly IDeviceService _deviceService;
    private readonly IRenderService _renderService;
    private readonly IDeviceVmFactory _deviceVmFactory;
    private readonly ISettingsService _settingsService;
    private readonly ISurfaceVmFactory _surfaceVmFactory;
    private readonly IWindowService _windowService;
    private List<SurfaceDeviceViewModel>? _initialSelection;
    private double _overlayOpacity;
    private bool _saving;
    [Notify] private bool _colorDevices;
    [Notify] private bool _colorFirstLedOnly;

    public SurfaceEditorViewModel(ICoreService coreService,
        ISurfaceVmFactory surfaceVmFactory,
        ISettingsService settingsService,
        IDeviceVmFactory deviceVmFactory,
        IWindowService windowService,
        IDeviceService deviceService,
        IRenderService renderService)
    {
        _surfaceVmFactory = surfaceVmFactory;
        _settingsService = settingsService;
        _deviceVmFactory = deviceVmFactory;
        _windowService = windowService;
        _deviceService = deviceService;
        _renderService = renderService;

        DisplayName = "Surface Editor";
        SurfaceDeviceViewModels = new ObservableCollection<SurfaceDeviceViewModel>(deviceService.EnabledDevices.OrderBy(d => d.ZIndex).Select(d => surfaceVmFactory.SurfaceDeviceViewModel(d, this)));
        ListDeviceViewModels = new ObservableCollection<ListDeviceViewModel>(deviceService.EnabledDevices.OrderBy(d => d.ZIndex).Select(d => surfaceVmFactory.ListDeviceViewModel(d)));

        AutoArrange = ReactiveCommand.CreateFromTask(ExecuteAutoArrange);
        IdentifyDevice = ReactiveCommand.Create<ArtemisDevice>(ExecuteIdentifyDevice);
        ViewProperties = ReactiveCommand.CreateFromTask<ArtemisDevice>(ExecuteViewProperties);
        BringToFront = ReactiveCommand.Create<ArtemisDevice>(ExecuteBringToFront);
        BringForward = ReactiveCommand.Create<ArtemisDevice>(ExecuteBringForward);
        SendToBack = ReactiveCommand.Create<ArtemisDevice>(ExecuteSendToBack);
        SendBackward = ReactiveCommand.Create<ArtemisDevice>(ExecuteSendBackward);

        this.WhenActivated(d =>
        {
            _renderService.FrameRendering += RenderServiceOnFrameRendering;
            _deviceService.DeviceAdded += DeviceServiceOnDeviceAdded;
            _deviceService.DeviceRemoved += DeviceServiceOnDeviceRemoved;
            _deviceService.DeviceStateChanged += DeviceServiceOnDeviceStateChanged;
            Disposable.Create(() =>
            {
                _renderService.FrameRendering -= RenderServiceOnFrameRendering;
                _deviceService.DeviceAdded -= DeviceServiceOnDeviceAdded;
                _deviceService.DeviceRemoved -= DeviceServiceOnDeviceRemoved;
                _deviceService.DeviceStateChanged -= DeviceServiceOnDeviceStateChanged;
            }).DisposeWith(d);
        });
    }
    
    public ViewModelBase? TitleBarViewModel => null;
    
    public ObservableCollection<SurfaceDeviceViewModel> SurfaceDeviceViewModels { get; }
    public ObservableCollection<ListDeviceViewModel> ListDeviceViewModels { get; }

    public ReactiveCommand<Unit, Unit> AutoArrange { get; }
    public ReactiveCommand<ArtemisDevice, Unit> IdentifyDevice { get; }
    public ReactiveCommand<ArtemisDevice, Unit> ViewProperties { get; }
    public ReactiveCommand<ArtemisDevice, Unit> BringToFront { get; }
    public ReactiveCommand<ArtemisDevice, Unit> BringForward { get; }
    public ReactiveCommand<ArtemisDevice, Unit> SendToBack { get; }
    public ReactiveCommand<ArtemisDevice, Unit> SendBackward { get; }

    public double MaxTextureSize => 4096 / _settingsService.GetSetting("Core.RenderScale", 0.5).Value;

    public void UpdateSelection(List<SurfaceDeviceViewModel> devices, bool expand, bool invert)
    {
        _initialSelection ??= SurfaceDeviceViewModels.Where(d => d.IsSelected).ToList();

        if (expand)
        {
            foreach (SurfaceDeviceViewModel surfaceDeviceViewModel in devices)
                surfaceDeviceViewModel.IsSelected = true;
        }
        else if (invert)
        {
            foreach (SurfaceDeviceViewModel surfaceDeviceViewModel in devices)
                surfaceDeviceViewModel.IsSelected = !_initialSelection.Contains(surfaceDeviceViewModel);
        }
        else
        {
            foreach (SurfaceDeviceViewModel surfaceDeviceViewModel in devices)
                surfaceDeviceViewModel.IsSelected = true;
            foreach (SurfaceDeviceViewModel surfaceDeviceViewModel in SurfaceDeviceViewModels.Except(devices))
                surfaceDeviceViewModel.IsSelected = false;
        }
    }

    public void FinishSelection()
    {
        _initialSelection = null;

        if (_saving)
            return;

        Task.Run(() =>
        {
            try
            {
                _saving = true;
                foreach (SurfaceDeviceViewModel surfaceDeviceViewModel in SurfaceDeviceViewModels)
                    surfaceDeviceViewModel.Apply();
                _deviceService.SaveDevices();
            }
            catch (Exception e)
            {
                _windowService.ShowExceptionDialog("Failed to update device positions", e);
            }
            finally
            {
                _saving = false;
            }
        });
    }

    public void ClearSelection()
    {
        foreach (SurfaceDeviceViewModel surfaceDeviceViewModel in SurfaceDeviceViewModels)
            surfaceDeviceViewModel.IsSelected = false;
    }

    public void StartMouseDrag(Point mousePosition)
    {
        foreach (SurfaceDeviceViewModel surfaceDeviceViewModel in SurfaceDeviceViewModels)
            surfaceDeviceViewModel.StartMouseDrag(mousePosition);
    }

    public void UpdateMouseDrag(Point mousePosition, bool round, bool ignoreOverlap)
    {
        foreach (SurfaceDeviceViewModel surfaceDeviceViewModel in SurfaceDeviceViewModels)
            surfaceDeviceViewModel.UpdateMouseDrag(mousePosition, round, ignoreOverlap);
    }

    // Device events are raised on the thread that added or removed the device
    private void DeviceServiceOnDeviceAdded(object? sender, DeviceEventArgs e)
    {
        Dispatcher.UIThread.Post(() => AddDevice(e.Device));
    }

    private void DeviceServiceOnDeviceRemoved(object? sender, DeviceEventArgs e)
    {
        Dispatcher.UIThread.Post(() => RemoveDevice(e.Device));
    }

    private void DeviceServiceOnDeviceStateChanged(object? sender, DeviceStateEventArgs e)
    {
        Dispatcher.UIThread.Post(() => UpdateDeviceState(e.Device));
    }

    private void UpdateDeviceState(ArtemisDevice device)
    {
        SurfaceDeviceViewModels.FirstOrDefault(vm => vm.Device == device)?.UpdateState();
        ListDeviceViewModels.FirstOrDefault(vm => vm.Device == device)?.UpdateState();
    }

    private void AddDevice(ArtemisDevice device)
    {
        if (!device.IsEnabled)
            return;

        SurfaceDeviceViewModels.Add(_surfaceVmFactory.SurfaceDeviceViewModel(device, this));
        ListDeviceViewModels.Add(_surfaceVmFactory.ListDeviceViewModel(device));
        SurfaceDeviceViewModels.Sort(l => l.Device.ZIndex * -1);
        ListDeviceViewModels.Sort(l => l.Device.ZIndex * -1);
    }

    private void RemoveDevice(ArtemisDevice device)
    {
        SurfaceDeviceViewModel? surfaceVm = SurfaceDeviceViewModels.FirstOrDefault(vm => vm.Device == device);
        ListDeviceViewModel? listVm = ListDeviceViewModels.FirstOrDefault(vm => vm.Device == device);
        if (surfaceVm != null)
            SurfaceDeviceViewModels.Remove(surfaceVm);
        if (listVm != null)
            ListDeviceViewModels.Remove(listVm);
    }

    private async Task ExecuteAutoArrange()
    {
        FAContentDialogResult contentDialogResult = await _windowService.CreateContentDialog()
            .WithTitle("Auto-arrange layout")
            .WithContent("Which preset would you like to apply? Your current settings will be overwritten.")
            .HavingPrimaryButton(b => b.WithText("Left-handed preset"))
            .HavingSecondaryButton(b => b.WithText("Right-handed preset"))
            .WithCloseButtonText("Cancel")
            .ShowAsync();
       
        if (contentDialogResult == FAContentDialogResult.Primary)
            _deviceService.AutoArrangeDevices(true);
        else if (contentDialogResult == FAContentDialogResult.Secondary)
            _deviceService.AutoArrangeDevices(false);
    }

    private void RenderServiceOnFrameRendering(object? sender, FrameRenderingEventArgs e)
    {
        // Animate the overlay because I'm vain
        if (ColorDevices && _overlayOpacity < 1)
            _overlayOpacity = Math.Min(1, _overlayOpacity + e.DeltaTime * 3);
        else if (!ColorDevices && _overlayOpacity > 0)
            _overlayOpacity = Math.Max(0, _overlayOpacity - e.DeltaTime * 3);

        if (_overlayOpacity == 0)
            return;

        using SKPaint paint = new();
        byte alpha = (byte) (Easings.CubicEaseInOut(_overlayOpacity) * 255);

        // Fill the entire canvas with a black backdrop
        paint.Color = SKColors.Black.WithAlpha(alpha);
        e.Canvas.DrawRect(e.Canvas.LocalClipBounds, paint);

        // Draw a rectangle for each LED
        foreach (ListDeviceViewModel listDeviceViewModel in ListDeviceViewModels)
        {
            // Order by position to accurately get the first LED
            List<ArtemisLed> leds = listDeviceViewModel.Device.Leds.OrderBy(l => l.RgbLed.Location.Y).ThenBy(l => l.RgbLed.Location.X).ToList();
            for (int index = 0; index < leds.Count; index++)
            {
                ArtemisLed artemisLed = leds[index];
                if ((ColorFirstLedOnly && index == 0) || !ColorFirstLedOnly)
                {
                    paint.Color = listDeviceViewModel.Color.WithAlpha(alpha);
                    e.Canvas.DrawRect(artemisLed.AbsoluteRectangle, paint);
                }
            }
        }
    }

    #region Context menu commands

    private void ExecuteIdentifyDevice(ArtemisDevice device)
    {
        _deviceService.IdentifyDevice(device);
    }

    private async Task ExecuteViewProperties(ArtemisDevice device)
    {
        await _windowService.ShowDialogAsync(_deviceVmFactory.DevicePropertiesViewModel(device));
    }

    private void ExecuteBringToFront(ArtemisDevice device)
    {
        SurfaceDeviceViewModel surfaceDeviceViewModel = SurfaceDeviceViewModels.First(d => d.Device == device);
        SurfaceDeviceViewModels.Move(SurfaceDeviceViewModels.IndexOf(surfaceDeviceViewModel), SurfaceDeviceViewModels.Count - 1);
        for (int i = 0; i < SurfaceDeviceViewModels.Count; i++)
        {
            SurfaceDeviceViewModel deviceViewModel = SurfaceDeviceViewModels[i];
            deviceViewModel.Device.ZIndex = i + 1;
        }

        ListDeviceViewModels.Sort(l => l.Device.ZIndex * -1);

        _deviceService.SaveDevices();
    }

    private void ExecuteBringForward(ArtemisDevice device)
    {
        SurfaceDeviceViewModel surfaceDeviceViewModel = SurfaceDeviceViewModels.First(d => d.Device == device);
        int currentIndex = SurfaceDeviceViewModels.IndexOf(surfaceDeviceViewModel);
        int newIndex = Math.Min(currentIndex + 1, SurfaceDeviceViewModels.Count - 1);
        SurfaceDeviceViewModels.Move(currentIndex, newIndex);

        for (int i = 0; i < SurfaceDeviceViewModels.Count; i++)
        {
            SurfaceDeviceViewModel deviceViewModel = SurfaceDeviceViewModels[i];
            deviceViewModel.Device.ZIndex = i + 1;
        }

        ListDeviceViewModels.Sort(l => l.Device.ZIndex * -1);

        _deviceService.SaveDevices();
    }

    private void ExecuteSendToBack(ArtemisDevice device)
    {
        SurfaceDeviceViewModel surfaceDeviceViewModel = SurfaceDeviceViewModels.First(d => d.Device == device);
        SurfaceDeviceViewModels.Move(SurfaceDeviceViewModels.IndexOf(surfaceDeviceViewModel), 0);
        for (int i = 0; i < SurfaceDeviceViewModels.Count; i++)
        {
            SurfaceDeviceViewModel deviceViewModel = SurfaceDeviceViewModels[i];
            deviceViewModel.Device.ZIndex = i + 1;
        }

        ListDeviceViewModels.Sort(l => l.Device.ZIndex * -1);

        _deviceService.SaveDevices();
    }

    private void ExecuteSendBackward(ArtemisDevice device)
    {
        SurfaceDeviceViewModel surfaceDeviceViewModel = SurfaceDeviceViewModels.First(d => d.Device == device);
        int currentIndex = SurfaceDeviceViewModels.IndexOf(surfaceDeviceViewModel);
        int newIndex = Math.Max(currentIndex - 1, 0);
        SurfaceDeviceViewModels.Move(currentIndex, newIndex);
        for (int i = 0; i < SurfaceDeviceViewModels.Count; i++)
        {
            SurfaceDeviceViewModel deviceViewModel = SurfaceDeviceViewModels[i];
            deviceViewModel.Device.ZIndex = i + 1;
        }

        ListDeviceViewModels.Sort(l => l.Device.ZIndex * -1);

        _deviceService.SaveDevices();
    }

    #endregion
}