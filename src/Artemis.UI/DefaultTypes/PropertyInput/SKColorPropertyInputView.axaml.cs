using System;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using ReactiveUI.Avalonia;

namespace Artemis.UI.DefaultTypes.PropertyInput;

public partial class SKColorPropertyInputView : ReactiveUserControl<SKColorPropertyInputViewModel>
{
    private FlyoutBase? _flyout;

    public SKColorPropertyInputView()
    {
        InitializeComponent();
    }

    private void ColorPicker_OnTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (_flyout != null)
        {
            _flyout.Opened -= FlyoutOnOpened;
            _flyout.Closed -= FlyoutOnClosed;
        }

        // Preview color changes while the flyout is open and apply them as one change when it closes
        _flyout = e.NameScope.Find<Button>("PART_FlyoutButton")?.Flyout;
        if (_flyout is PopupFlyoutBase popupFlyout)
            popupFlyout.Placement = PlacementMode.Right;
        if (_flyout != null)
        {
            _flyout.Opened += FlyoutOnOpened;
            _flyout.Closed += FlyoutOnClosed;
        }
    }

    private void FlyoutOnOpened(object? sender, EventArgs e)
    {
        ViewModel?.StartPreview();
    }

    private void FlyoutOnClosed(object? sender, EventArgs e)
    {
        ViewModel?.ApplyPreview();
    }
}
