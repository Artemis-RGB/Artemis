using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using ReactiveUI.Avalonia;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Section;

public partial class DesignSectionView : ReactiveUserControl<DesignSectionViewModel>
{
    private const double DragThreshold = 4;

    private Point? _pressedAt;
    private DesignItemViewModel? _pressedItem;
    private SettingDragController? _drag;

    public DesignSectionView()
    {
        InitializeComponent();
    }

    private void SectionTitleOnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ViewModel?.Select();
    }

    private void ItemOnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control {DataContext: DesignItemViewModel item} row)
            return;

        item.Select();
        if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed)
            return;

        // Capturing keeps the moves and the release coming here while the pointer is over other rows or sections
        _pressedAt = e.GetPosition(this);
        _pressedItem = item;
        e.Pointer.Capture(row);
    }

    private void ItemOnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_drag != null)
        {
            _drag.Move(e);
            return;
        }

        if (_pressedAt == null || _pressedItem == null || sender is not Border row)
            return;

        Vector moved = e.GetPosition(this) - _pressedAt.Value;
        if (moved.Length < DragThreshold)
            return;

        _drag = SettingDragController.Start(row, _pressedItem, e);
        _drag?.Move(e);
    }

    private void ItemOnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _drag?.End(true);
        EndDrag(e.Pointer);
    }

    private void ItemOnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _drag?.End(false);
        EndDrag(null);
    }

    private void EndDrag(IPointer? pointer)
    {
        _drag = null;
        _pressedAt = null;
        _pressedItem = null;
        pointer?.Capture(null);
    }
}
