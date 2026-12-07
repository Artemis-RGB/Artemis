using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.PanAndZoom;
using Avalonia.Input;
using Avalonia.Interactivity;
using Artemis.UI.Shared.Events;
using Avalonia.Media;
using Avalonia.Threading;
using ReactiveUI;
using ReactiveUI.Avalonia;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;

public partial class PreviewView : ReactiveUserControl<PreviewViewModel>
{
    private bool _movedByUser;

    public PreviewView()
    {
        InitializeComponent();

        ZoomBorder.PropertyChanged += ZoomBorderOnPropertyChanged;
        ZoomBorder.PointerMoved += ZoomBorderOnPointerMoved;
        ZoomBorder.PointerWheelChanged += ZoomBorderOnPointerWheelChanged;
        UpdateZoomBorderBackground();

        this.WhenActivated(d =>
        {
            PreviewViewModel vm = ViewModel!;
            vm.AutoFitRequested += ViewModelOnAutoFitRequested;
            Disposable.Create(() => vm.AutoFitRequested -= ViewModelOnAutoFitRequested).DisposeWith(d);

            vm.WhenAnyValue(v => v.ZoneEditor).Subscribe(ZoneEditorChanged).DisposeWith(d);

            // The device headers follow their devices around while zooming and panning
            ContainerGrid.GetObservable(RenderTransformProperty).Subscribe(_ => UpdateDeviceHeaders()).DisposeWith(d);
            this.GetObservable(BoundsProperty).Subscribe(_ => UpdateDeviceHeaders()).DisposeWith(d);
            // Chips need their own size to be placed, which is only known after they're laid out
            Observable.FromEventPattern(h => DeviceHeaders.LayoutUpdated += h, h => DeviceHeaders.LayoutUpdated -= h).Subscribe(_ => UpdateDeviceHeaders()).DisposeWith(d);
        });

        this.WhenAnyValue(v => v.Bounds).Where(_ => !_movedByUser).Subscribe(_ => AutoFit(true));
    }

    private ZoneEditorViewModel? ZoneEditor => ViewModel?.ZoneEditor;

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        ZoneEditorViewModel? editor = ZoneEditor;
        if (editor == null || e.Handled)
            return;

        bool control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        switch (e.Key)
        {
            // Escape first drops a box that's being dragged, then stops editing
            case Key.Escape when SelectionRectangle.IsSelecting:
                SelectionRectangle.CancelSelection();
                break;
            case Key.Escape:
                ViewModel?.StopEditing();
                break;
            case Key.Z when control:
                editor.Undo.Execute().Subscribe();
                break;
            case Key.A when control:
                editor.SelectAll.Execute().Subscribe();
                break;
            case Key.I when control:
                editor.Invert.Execute().Subscribe();
                break;
            case Key.Delete or Key.Back:
                editor.Clear.Execute().Subscribe();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void ZoneEditorChanged(ZoneEditorViewModel? zoneEditor)
    {
        ZoomBorder.Cursor = zoneEditor != null ? new Cursor(StandardCursorType.Cross) : Cursor.Default;
        SelectionRectangle.CancelSelection();

        if (zoneEditor != null)
        {
            ZoomBorder.Focus();
            Dispatcher.UIThread.Post(UpdateDeviceHeaders, DispatcherPriority.Loaded);
        }
    }

    private void FitButton_OnClick(object? sender, RoutedEventArgs e)
    {
        AutoFit(false);
    }

    private void ZoomBorder_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // A middle double-click brings everything back into view, like the fit button
        if (e.ClickCount == 2 && e.GetCurrentPoint(ZoomBorder).Properties.IsMiddleButtonPressed)
            AutoFit(false);
    }

    private void ZoomBorderOnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (e.GetCurrentPoint(ZoomBorder).Properties.IsMiddleButtonPressed)
            _movedByUser = true;
    }

    private void ZoomBorder_OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        // A click toggles the LED under the pointer; attached in XAML so it runs before the selection rectangle resets IsSelecting
        if (ZoneEditor == null || SelectionRectangle.IsSelecting || e.InitialPressMouseButton != MouseButton.Left)
            return;

        Point position = e.GetPosition(ContainerGrid);
        ArtemisLed? led = ZoneEditor.GetLedAt(position.X, position.Y);
        if (led != null)
            ZoneEditor.Toggle(led);
        ZoomBorder.Focus();
    }

    private void SelectionRectangle_OnSelectionUpdated(object? sender, SelectionRectangleEventArgs e)
    {
        ZoneEditor?.PreviewChange(GetLedsIn(e.Rectangle), GetSelectionMode(e.KeyModifiers));
    }

    private void SelectionRectangle_OnSelectionFinished(object? sender, SelectionRectangleEventArgs e)
    {
        ZoneEditor?.CommitChange(GetLedsIn(e.Rectangle), GetSelectionMode(e.KeyModifiers));
        ZoomBorder.Focus();
    }

    private void SelectionRectangle_OnSelectionCancelled(object? sender, EventArgs e)
    {
        ZoneEditor?.CancelChange();
    }

    // Like the Windows desktop: a box replaces the selection, Shift adds to it, Alt takes away from it
    private static ZoneSelectionMode GetSelectionMode(KeyModifiers modifiers)
    {
        if (modifiers.HasFlag(KeyModifiers.Alt))
            return ZoneSelectionMode.Remove;
        return modifiers.HasFlag(KeyModifiers.Shift) ? ZoneSelectionMode.Add : ZoneSelectionMode.Replace;
    }

    private List<ArtemisLed> GetLedsIn(Rect rect)
    {
        return ZoneEditor?.GetLedsIn(rect.Left, rect.Top, rect.Right, rect.Bottom) ?? [];
    }

    private void UpdateDeviceHeaders()
    {
        if (ZoneEditor == null)
            return;

        // Each chip sits just above the top-left corner of its device
        foreach (ZoneDeviceHeaderViewModel header in ZoneEditor.Headers)
        {
            Point? topLeft = ContainerGrid.TranslatePoint(new Point(header.Device.Rectangle.Left, header.Device.Rectangle.Top), ZoneEditorOverlay);
            if (topLeft == null)
                continue;

            double height = DeviceHeaders.ContainerFromItem(header)?.Bounds.Height ?? 0;
            header.X = topLeft.Value.X;
            header.Y = topLeft.Value.Y - height - 6;
        }
    }

    private void ZoomBorderOnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        _movedByUser = true;
    }

    private void ViewModelOnAutoFitRequested(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() => AutoFit(false));
    }

    private void ZoomBorderOnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property.Name == nameof(ZoomBorder.Background))
            UpdateZoomBorderBackground();
    }

    private void UpdateZoomBorderBackground()
    {
        if (ZoomBorder.Background is VisualBrush visualBrush)
            visualBrush.DestinationRect = new RelativeRect(ZoomBorder.OffsetX, ZoomBorder.OffsetY, 20, 20, RelativeUnit.Absolute);
    }

    private void ZoomBorder_OnZoomChanged(object sender, ZoomChangedEventArgs e)
    {
        UpdateZoomBorderBackground();
        UpdateDeviceHeaders();
    }

    private void AutoFit(bool skipTransitions)
    {
        if (ViewModel == null || !ViewModel.Devices.Any())
            return;

        double left = ViewModel.Devices.Select(d => d.Rectangle.Left).Min();
        double top = ViewModel.Devices.Select(d => d.Rectangle.Top).Min();
        double bottom = ViewModel.Devices.Select(d => d.Rectangle.Bottom).Max();
        double right = ViewModel.Devices.Select(d => d.Rectangle.Right).Max();

        // Add a 10 pixel margin around the rect
        Rect scriptRect = new(new Point(left - 10, top - 10), new Point(right + 10, bottom + 10));

        // The scale depends on the available space
        double scale = Math.Min(3, Math.Min(Bounds.Width / scriptRect.Width, Bounds.Height / scriptRect.Height));

        // Pan and zoom to make the script fit
        ZoomBorder.Zoom(scale, 0, 0, skipTransitions);
        ZoomBorder.Pan(Bounds.Center.X - scriptRect.Center.X * scale, Bounds.Center.Y - scriptRect.Center.Y * scale, skipTransitions);

        _movedByUser = false;
    }
}
