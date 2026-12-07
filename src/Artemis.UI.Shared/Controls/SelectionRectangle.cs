using System;
using Artemis.UI.Shared.Events;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Artemis.UI.Shared;

/// <summary>
///     Draws a selection box while the user drags with the left mouse button over the <see cref="InputElement" />.
/// </summary>
/// <remarks>
///     Place it in the same panel as the content being selected, the rectangles it reports are in that panel's
///     coordinates. It keeps the same thickness on screen at any zoom level.
/// </remarks>
public class SelectionRectangle : Control
{
    // How far the pointer moves before a press becomes a drag, in pixels on screen
    private const double DragThreshold = 4;

    /// <summary>
    ///     Defines the <see cref="Background" /> property.
    /// </summary>
    public static readonly StyledProperty<IBrush> BackgroundProperty =
        AvaloniaProperty.Register<SelectionRectangle, IBrush>(nameof(Background), new SolidColorBrush(Colors.CadetBlue, 0.25));

    /// <summary>
    ///     Defines the <see cref="BorderBrush" /> property.
    /// </summary>
    public static readonly StyledProperty<IBrush> BorderBrushProperty =
        AvaloniaProperty.Register<SelectionRectangle, IBrush>(nameof(BorderBrush), new SolidColorBrush(Colors.CadetBlue));

    /// <summary>
    ///     Defines the <see cref="BorderThickness" /> property.
    /// </summary>
    public static readonly StyledProperty<double> BorderThicknessProperty =
        AvaloniaProperty.Register<SelectionRectangle, double>(nameof(BorderThickness), 1);

    /// <summary>
    ///     Defines the <see cref="BorderRadius" /> property.
    /// </summary>
    public static readonly StyledProperty<double> BorderRadiusProperty =
        AvaloniaProperty.Register<SelectionRectangle, double>(nameof(BorderRadius));

    /// <summary>
    ///     Defines the <see cref="InputElement" /> property.
    /// </summary>
    public static readonly StyledProperty<InputElement?> InputElementProperty =
        AvaloniaProperty.Register<SelectionRectangle, InputElement?>(nameof(InputElement));

    /// <summary>
    ///     Defines the <see cref="ZoomRatio" /> property.
    /// </summary>
    [Obsolete("The zoom is detected automatically, this property is ignored.")]
    public static readonly StyledProperty<double> ZoomRatioProperty =
        AvaloniaProperty.Register<SelectionRectangle, double>(nameof(ZoomRatio), 1);

    /// <summary>
    ///     Defines the read-only <see cref="IsSelecting" /> property.
    /// </summary>
    public static readonly DirectProperty<SelectionRectangle, bool> IsSelectingProperty = AvaloniaProperty.RegisterDirect<SelectionRectangle, bool>(nameof(IsSelecting), o => o.IsSelecting);

    private Rect? _absoluteRect;
    private Point _absoluteStartPosition;
    private Rect? _displayRect;
    private bool _isSelecting;
    private KeyModifiers _keyModifiers;
    private Point _lastInputPosition;
    private Point _lastPosition;
    private InputElement? _oldInputElement;
    private Point? _pressedAt;
    private Point _startPosition;

    static SelectionRectangle()
    {
        AffectsRender<SelectionRectangle>(BackgroundProperty, BorderBrushProperty, BorderThicknessProperty, BorderRadiusProperty);
    }

    /// <inheritdoc />
    public SelectionRectangle()
    {
        IsHitTestVisible = false;
        PropertyChanged += OnPropertyChanged;
        PointerCaptureLost += OnPointerCaptureLost;
    }

    /// <summary>
    ///     Gets or sets a brush used to paint the control's background.
    /// </summary>
    public IBrush Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <summary>
    ///     Gets or sets a brush used to paint the control's border
    /// </summary>
    public IBrush BorderBrush
    {
        get => GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    /// <summary>
    ///     Gets or sets the width of the control's border, in pixels on screen.
    /// </summary>
    public double BorderThickness
    {
        get => GetValue(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    /// <summary>
    ///     Gets or sets the radius of the control's border, in pixels on screen.
    /// </summary>
    public double BorderRadius
    {
        get => GetValue(BorderRadiusProperty);
        set => SetValue(BorderRadiusProperty, value);
    }

    /// <summary>
    ///     Gets or sets the element that captures input for the selection rectangle.
    /// </summary>
    public InputElement? InputElement
    {
        get => GetValue(InputElementProperty);
        set => SetValue(InputElementProperty, value);
    }

    /// <summary>
    ///     Gets or sets the zoom ratio to counteract when drawing.
    /// </summary>
    [Obsolete("The zoom is detected automatically, this property is ignored.")]
    public double ZoomRatio
    {
        get => GetValue(ZoomRatioProperty);
        set => SetValue(ZoomRatioProperty, value);
    }

    /// <summary>
    ///     Gets a boolean indicating whether the selection rectangle is currently performing a selection.
    /// </summary>
    public bool IsSelecting
    {
        get => _isSelecting;
        private set => SetAndRaise(IsSelectingProperty, ref _isSelecting, value);
    }

    /// <summary>
    ///     Occurs when the selection rect is being updated, indicating the user is dragging.
    /// </summary>
    public event EventHandler<SelectionRectangleEventArgs>? SelectionUpdated;

    /// <summary>
    ///     Occurs when the selection has finished, indicating the user stopped dragging.
    /// </summary>
    public event EventHandler<SelectionRectangleEventArgs>? SelectionFinished;

    /// <summary>
    ///     Occurs when a selection ended without finishing, through <see cref="CancelSelection" /> or because another
    ///     element took the pointer.
    /// </summary>
    public event EventHandler? SelectionCancelled;

    /// <summary>
    ///     Stops the current selection without finishing it.
    /// </summary>
    public void CancelSelection()
    {
        if (!IsSelecting)
            return;

        Reset();
        SelectionCancelled?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     Invokes the <see cref="SelectionUpdated" /> event
    /// </summary>
    protected virtual void OnSelectionUpdated(SelectionRectangleEventArgs e)
    {
        SelectionUpdated?.Invoke(this, e);
    }

    /// <summary>
    ///     Invokes the <see cref="SelectionFinished" /> event
    /// </summary>
    protected virtual void OnSelectionFinished(SelectionRectangleEventArgs e)
    {
        SelectionFinished?.Invoke(this, e);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext drawingContext)
    {
        if (_displayRect == null)
            return;

        // Undo the zoom of the content this control sits in, so the border looks the same at any zoom level
        double scale = GetScale();
        drawingContext.DrawRectangle(Background, new Pen(BorderBrush, BorderThickness / scale), _displayRect.Value, BorderRadius / scale, BorderRadius / scale);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        SubscribeToInputElement();
        base.OnAttachedToVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnsubscribeFromInputElement();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == InputElementProperty)
            SubscribeToInputElement();
    }

    private void InputElementOnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // A press something else handled, like dragging a device, doesn't start a selection here
        _pressedAt = null;
        if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || !IsEffectivelyVisible || !IsEffectivelyEnabled)
            return;

        _pressedAt = e.GetPosition(InputElement);
        _startPosition = e.GetPosition(Parent as Visual);
        _absoluteStartPosition = e.GetPosition(VisualRoot as Visual);
    }

    private void InputElementOnPointerMoved(object? sender, PointerEventArgs e)
    {
        // Point moved seems to trigger when the element under the mouse changes?
        // I'm not sure why this is needed but this check makes sure the position really hasn't changed.
        Point position = e.GetCurrentPoint(null).Position;
        if (position == _lastPosition)
            return;

        _lastPosition = position;

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        Point inputPosition = e.GetPosition(InputElement);
        if (!ReferenceEquals(e.Pointer.Captured, this))
        {
            if (!IsEffectivelyVisible || !IsEffectivelyEnabled)
                return;

            if (_pressedAt != null)
            {
                Vector moved = inputPosition - _pressedAt.Value;
                if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
                    return;
            }
            else
            {
                // The press was handled by something else, start where the pointer is now
                _startPosition = e.GetPosition(Parent as Visual);
                _absoluteStartPosition = e.GetPosition(VisualRoot as Visual);
            }

            e.Pointer.Capture(this);
            _displayRect = null;
            IsSelecting = true;
        }

        _lastInputPosition = inputPosition;
        _keyModifiers = e.KeyModifiers;
        UpdateRectangles();
    }

    private void InputElementOnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _pressedAt = null;
        if (!ReferenceEquals(e.Pointer.Captured, this))
            return;

        _keyModifiers = e.KeyModifiers;
        UpdateRectangles();
        Rect? displayRect = _displayRect;
        Rect? absoluteRect = _absoluteRect;

        // Reset before releasing the pointer, so losing the capture doesn't count as a cancellation
        Reset();
        e.Pointer.Capture(null);

        if (displayRect != null && absoluteRect != null)
        {
            OnSelectionFinished(new SelectionRectangleEventArgs(displayRect.Value, absoluteRect.Value, e.KeyModifiers));
            e.Handled = true;
        }
    }

    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        CancelSelection();
    }

    private void UpdateRectangles()
    {
        if (InputElement == null)
            return;

        Point? currentPosition = InputElement.TranslatePoint(_lastInputPosition, Parent as Visual ?? this);
        Point? absoluteCurrentPosition = InputElement.TranslatePoint(_lastInputPosition, VisualRoot as Visual ?? this);
        if (currentPosition == null || absoluteCurrentPosition == null)
            return;

        Rect displayRect = new(
            new Point(Math.Min(_startPosition.X, currentPosition.Value.X), Math.Min(_startPosition.Y, currentPosition.Value.Y)),
            new Point(Math.Max(_startPosition.X, currentPosition.Value.X), Math.Max(_startPosition.Y, currentPosition.Value.Y))
        );
        if (displayRect == _displayRect)
            return;

        _displayRect = displayRect;
        _absoluteRect = new Rect(
            new Point(Math.Min(_absoluteStartPosition.X, absoluteCurrentPosition.Value.X), Math.Min(_absoluteStartPosition.Y, absoluteCurrentPosition.Value.Y)),
            new Point(Math.Max(_absoluteStartPosition.X, absoluteCurrentPosition.Value.X), Math.Max(_absoluteStartPosition.Y, absoluteCurrentPosition.Value.Y))
        );

        OnSelectionUpdated(new SelectionRectangleEventArgs(_displayRect.Value, _absoluteRect.Value, _keyModifiers));
        InvalidateVisual();
    }

    private double GetScale()
    {
        Matrix? matrix = VisualRoot is Visual root ? this.TransformToVisual(root) : null;
        if (matrix == null)
            return 1;

        double scale = Math.Sqrt(matrix.Value.M11 * matrix.Value.M11 + matrix.Value.M12 * matrix.Value.M12);
        return scale > 0 ? scale : 1;
    }

    private void Reset()
    {
        _pressedAt = null;
        _displayRect = null;
        _absoluteRect = null;
        IsSelecting = false;
        InvalidateVisual();
    }

    private void SubscribeToInputElement()
    {
        UnsubscribeFromInputElement();

        _oldInputElement = InputElement;
        if (_oldInputElement == null)
            return;

        // Handled presses and releases still reset the state of the previous press
        _oldInputElement.AddHandler(PointerPressedEvent, InputElementOnPointerPressed, handledEventsToo: true);
        _oldInputElement.PointerMoved += InputElementOnPointerMoved;
        _oldInputElement.AddHandler(PointerReleasedEvent, InputElementOnPointerReleased, handledEventsToo: true);
    }

    private void UnsubscribeFromInputElement()
    {
        if (_oldInputElement == null)
            return;

        _oldInputElement.RemoveHandler(PointerPressedEvent, InputElementOnPointerPressed);
        _oldInputElement.PointerMoved -= InputElementOnPointerMoved;
        _oldInputElement.RemoveHandler(PointerReleasedEvent, InputElementOnPointerReleased);
        _oldInputElement = null;
    }
}
