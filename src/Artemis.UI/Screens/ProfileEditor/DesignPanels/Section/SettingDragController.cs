using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Section;

/// <summary>
///     Drags a setting to another place in the list of what users see, while the other rows slide out of its way.
/// </summary>
/// <remarks>
///     A snapshot of the row follows the pointer in the overlay layer of the window, where nothing clips or covers it, while
///     the row itself keeps its place invisibly. The other rows slide through the transition on their render transform.
/// </remarks>
internal sealed class SettingDragController
{
    private const double AutoScrollMargin = 48;
    private const double AutoScrollSpeed = 0.5;
    private static readonly TimeSpan GlideDuration = TimeSpan.FromMilliseconds(250);
    private static readonly Easing GlideEasing = new SplineEasing(0.2, 0.8, 0.2, 1);

    private readonly Border _row;
    private readonly DesignItemViewModel _item;
    private readonly TopLevel _topLevel;
    private readonly ScrollViewer _scrollViewer;
    private readonly Visual _content;
    private readonly OverlayLayer _overlay;
    private readonly Border _ghost;
    private readonly List<Slot> _slots;
    private readonly DispatcherTimer _autoScroll;
    private readonly Point _ghostOrigin;
    private readonly double _pressedAt;
    private readonly double _height;
    private readonly double _shift;
    private readonly int _order;

    private Point _pointer;
    private bool _ended;

    private SettingDragController(Border row, DesignItemViewModel item, TopLevel topLevel, ScrollViewer scrollViewer, Visual content, OverlayLayer overlay, Point pointer)
    {
        _row = row;
        _item = item;
        _topLevel = topLevel;
        _scrollViewer = scrollViewer;
        _content = content;
        _overlay = overlay;
        _pointer = pointer;
        _pressedAt = (topLevel.TranslatePoint(pointer, overlay) ?? default).Y;

        List<Slot> rows = FindRows().OrderBy(s => s.Top).ToList();
        _order = rows.FindIndex(s => s.Row == row);
        _height = row.Bounds.Height;
        // Rows of a section are stacked with a little spacing, the dragged row leaves that behind too
        _shift = _height + (row.FindAncestorOfType<StackPanel>() is { } panel ? panel.Spacing : 0);
        rows.RemoveAt(_order);
        _slots = rows;

        _ghostOrigin = Snap(row.TranslatePoint(new Point(0, 0), overlay) ?? default);
        _ghost = CreateGhost(row);
        Canvas.SetLeft(_ghost, _ghostOrigin.X);
        Canvas.SetTop(_ghost, _ghostOrigin.Y);
        overlay.Children.Add(_ghost);
        row.Opacity = 0;

        _autoScroll = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input, (_, _) => AutoScroll());
        _autoScroll.Start();
        topLevel.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>
    ///     Starts dragging the provided row, <see langword="null" /> when it isn't part of the designer's list.
    /// </summary>
    public static SettingDragController? Start(Border row, DesignItemViewModel item, PointerEventArgs e)
    {
        if (TopLevel.GetTopLevel(row) is not { } topLevel ||
            row.FindAncestorOfType<ScrollViewer>() is not {Content: Visual content} scrollViewer ||
            OverlayLayer.GetOverlayLayer(row) is not { } overlay)
            return null;

        return new SettingDragController(row, item, topLevel, scrollViewer, content, overlay, e.GetPosition(topLevel));
    }

    /// <summary>
    ///     Moves the dragged row to the pointer and slides the other rows out of its way.
    /// </summary>
    public void Move(PointerEventArgs e)
    {
        _pointer = e.GetPosition(_topLevel);
        Update();
    }

    /// <summary>
    ///     Ends the drag, moving the setting to where it was dropped or, when cancelled, back to where it came from.
    /// </summary>
    public void End(bool drop)
    {
        if (_ended)
            return;
        _ended = true;

        _autoScroll.Stop();
        _topLevel.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);

        // Where every other row is on screen right now, to glide each one from there to its new place
        Dictionary<object, double> from = _slots.ToDictionary(s => s.Key, s => s.Top + s.Offset);

        (DesignSectionViewModel Section, int Index)? target = drop ? FindTarget() : null;
        if (target != null)
        {
            target.Value.Section.MoveItemHere(_item.Item, target.Value.Index);
            _topLevel.UpdateLayout();
        }

        Border? landing = GlideRows(from);
        GlideGhost(landing ?? _row);
    }

    private void Update()
    {
        // The snapshot stays over the visible part of the list, that's where it can be dropped
        double top = _ghostOrigin.Y + (_topLevel.TranslatePoint(_pointer, _overlay) ?? default).Y - _pressedAt;
        double visibleTop = (_scrollViewer.TranslatePoint(new Point(0, 0), _overlay) ?? default).Y;
        double visibleBottom = visibleTop + _scrollViewer.Bounds.Height;
        top = Math.Clamp(top, visibleTop, Math.Max(visibleTop, visibleBottom - _height));
        _ghost.RenderTransform = Translate(Snap(top - _ghostOrigin.Y));

        // Like the drop will: rows between where the setting was and where it goes make room by moving up or down
        double center = (_overlay.TranslatePoint(new Point(0, top + _height / 2), _content) ?? default).Y;
        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            double offset = 0;
            if (i >= _order && center > slot.Center)
                offset = -_shift;
            else if (i < _order && center < slot.Center && !(i == 0 && slot.IsTitle))
                offset = _shift;

            if (slot.Offset == offset)
                continue;
            slot.Offset = offset;
            slot.Row.RenderTransform = Translate(offset);
        }
    }

    private (DesignSectionViewModel Section, int Index)? FindTarget()
    {
        // After the last row that moved up, or before the first row that moved down
        int last = _slots.FindLastIndex(s => s.Offset < 0);
        if (last != -1)
        {
            Slot slot = _slots[last];
            return slot.IsTitle ? (slot.Section, 0) : (slot.Section, slot.Index + 1);
        }

        int first = _slots.FindIndex(s => s.Offset > 0);
        if (first == -1)
            return null;

        Slot below = _slots[first];
        if (!below.IsTitle)
            return (below.Section, below.Index);

        // Above a section title is the end of the section before it
        DesignSectionViewModel previous = first > 0 ? _slots[first - 1].Section : below.Section;
        return (previous, previous == below.Section ? 0 : previous.Section.Items.Count);
    }

    // Slides every other row from where it was on screen to where the layout put it, returns the row of the dragged setting
    private Border? GlideRows(Dictionary<object, double> from)
    {
        foreach (Border row in _content.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("design-row")))
        {
            row.Transitions = null;
            row.RenderTransform = TransformOperations.Identity;
        }

        Border? landing = null;
        List<Border> rows = [];
        foreach (Slot slot in FindRows().ToList())
        {
            rows.Add(slot.Row);
            if (slot.Key == _item.Item)
            {
                // Moving to another section gives the setting a new row, it stays hidden until the snapshot lands on it
                landing = slot.Row;
                landing.Opacity = 0;
            }
            else if (from.TryGetValue(slot.Key, out double top))
            {
                slot.Row.RenderTransform = Translate(top - slot.Top);
            }
        }

        // Let the rows render where they were for one frame, then let their transitions take them home
        _topLevel.RequestAnimationFrame(_ =>
        {
            foreach (Border row in rows)
            {
                row.ClearValue(Animatable.TransitionsProperty);
                row.RenderTransform = TransformOperations.Identity;
            }
        });
        return landing;
    }

    private void GlideGhost(Border landing)
    {
        double target = (landing.TranslatePoint(new Point(0, 0), _overlay) ?? _ghostOrigin).Y - _ghostOrigin.Y;
        _ghost.Transitions =
        [
            new TransformOperationsTransition {Property = Visual.RenderTransformProperty, Duration = GlideDuration, Easing = GlideEasing},
            new BoxShadowsTransition {Property = Border.BoxShadowProperty, Duration = GlideDuration, Easing = GlideEasing}
        ];
        _ghost.RenderTransform = Translate(Snap(target));
        _ghost.BoxShadow = default;

        DispatcherTimer.RunOnce(() =>
        {
            landing.Opacity = 1;
            _row.Opacity = 1;
            _overlay.Children.Remove(_ghost);
        }, GlideDuration);
    }

    private void AutoScroll()
    {
        Point? topLeft = _scrollViewer.TranslatePoint(new Point(0, 0), _topLevel);
        if (topLeft == null)
            return;

        double top = topLeft.Value.Y;
        double bottom = top + _scrollViewer.Bounds.Height;
        double speed = 0;
        if (_pointer.Y < top + AutoScrollMargin)
            speed = -(top + AutoScrollMargin - _pointer.Y) * AutoScrollSpeed;
        else if (_pointer.Y > bottom - AutoScrollMargin)
            speed = (_pointer.Y - (bottom - AutoScrollMargin)) * AutoScrollSpeed;
        if (speed == 0)
            return;

        double maxOffset = Math.Max(0, _scrollViewer.Extent.Height - _scrollViewer.Viewport.Height);
        double offset = Math.Clamp(_scrollViewer.Offset.Y + speed, 0, maxOffset);
        if (Math.Abs(offset - _scrollViewer.Offset.Y) < 0.1)
            return;

        _scrollViewer.Offset = _scrollViewer.Offset.WithY(offset);
        Update();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        End(false);
        e.Handled = true;
    }

    private IEnumerable<Slot> FindRows()
    {
        foreach (Border row in _content.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("design-row") && b.IsEffectivelyVisible))
        {
            DesignSectionViewModel? section = row.FindAncestorOfType<DesignSectionView>()?.ViewModel;
            if (section == null || row.TranslatePoint(new Point(0, 0), _content) is not { } position)
                continue;

            // Without its current transform, so positions are where the layout put the row
            double top = position.Y - (row.RenderTransform?.Value.M32 ?? 0);
            switch (row.DataContext)
            {
                case DesignItemViewModel item:
                    yield return new Slot(row, item.Item, section, section.Section.Items.IndexOf(item.Item), top);
                    break;
                case DesignSectionViewModel:
                    yield return new Slot(row, section.Section, section, -1, top);
                    break;
            }
        }
    }

    // A picture of the row on a lifted card, the card is rounded and casts a shadow
    private static Border CreateGhost(Border row)
    {
        // Resources of the theme the row is shown in, without the variant the light theme's values come back
        IBrush? background = row.TryFindResource("SolidBackgroundFillColorQuarternaryBrush", row.ActualThemeVariant, out object? brush) ? brush as IBrush : null;
        Color stroke = row.TryFindResource("ControlStrongStrokeColorDefault", row.ActualThemeVariant, out object? color) && color is Color strokeColor ? strokeColor : Colors.White;

        // Text drawn onto a transparent bitmap with subpixel smoothing comes out fringed, so the row briefly gets the card's
        // opaque background and grayscale smoothing while it is captured
        double scaling = TopLevel.GetTopLevel(row)?.RenderScaling ?? 1;
        PixelSize size = PixelSize.FromSize(row.Bounds.Size, scaling);
        RenderTargetBitmap snapshot = new(new PixelSize(Math.Max(1, size.Width), Math.Max(1, size.Height)), new Vector(96 * scaling, 96 * scaling));
        TextRenderingMode textRendering = RenderOptions.GetTextRenderingMode(row);
        row.Background = background;
        RenderOptions.SetTextRenderingMode(row, TextRenderingMode.Antialias);
        snapshot.Render(row);
        RenderOptions.SetTextRenderingMode(row, textRendering);
        row.ClearValue(Border.BackgroundProperty);
        return new Border
        {
            Width = row.Bounds.Width,
            Height = row.Bounds.Height,
            CornerRadius = new CornerRadius(8),
            Background = background,
            BorderBrush = new SolidColorBrush(stroke, 0.3),
            BorderThickness = new Thickness(1),
            BoxShadow = BoxShadows.Parse("0 12 32 -4 #73000000, 0 2 8 0 #40000000"),
            IsHitTestVisible = false,
            Child = new Border
            {
                CornerRadius = new CornerRadius(7),
                ClipToBounds = true,
                Child = new Image {Source = snapshot, Stretch = Stretch.None, Margin = new Thickness(-1)}
            }
        };
    }

    private static TransformOperations Translate(double y)
    {
        TransformOperations.Builder builder = TransformOperations.CreateBuilder(1);
        builder.AppendTranslate(0, y);
        return builder.Build();
    }

    // The snapshot is a bitmap, it stays sharp only when drawn on whole device pixels
    private double Snap(double value)
    {
        return Math.Round(value * _topLevel.RenderScaling) / _topLevel.RenderScaling;
    }

    private Point Snap(Point point)
    {
        return new Point(Snap(point.X), Snap(point.Y));
    }

    private sealed class Slot(Border row, object key, DesignSectionViewModel section, int index, double top)
    {
        public Border Row { get; } = row;
        public object Key { get; } = key;
        public DesignSectionViewModel Section { get; } = section;
        public int Index { get; } = index;
        public double Top { get; } = top;
        public double Center => Top + Row.Bounds.Height / 2;
        public bool IsTitle => Index == -1;
        public double Offset { get; set; }
    }
}
