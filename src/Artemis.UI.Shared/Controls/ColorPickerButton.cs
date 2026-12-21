using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;
using FluentAvalonia.Core;

namespace Artemis.UI.Shared;

/// <summary>
///     Represents a button that shows the current color and lets the user pick a new color in a flyout.
///     <para>
///         The color is applied live while the user picks it, use <see cref="FlyoutOpened" /> and
///         <see cref="FlyoutClosed" /> to group the changes, for example into a single undoable command.
///     </para>
/// </summary>
public class ColorPickerButton : TemplatedControl
{
    /// <summary>
    ///     Gets or sets the current color.
    /// </summary>
    public static readonly StyledProperty<Color> ColorProperty =
        AvaloniaProperty.Register<ColorPickerButton, Color>(nameof(Color), Colors.White, defaultBindingMode: BindingMode.TwoWay);

    /// <summary>
    ///     Gets or sets a boolean indicating whether the user can change the alpha channel.
    /// </summary>
    public static readonly StyledProperty<bool> IsAlphaEnabledProperty =
        AvaloniaProperty.Register<ColorPickerButton, bool>(nameof(IsAlphaEnabled), true);

    /// <summary>
    ///     Gets or sets the desired flyout placement.
    /// </summary>
    public static readonly StyledProperty<PlacementMode> FlyoutPlacementProperty =
        AvaloniaProperty.Register<ColorPickerButton, PlacementMode>(nameof(FlyoutPlacement), PlacementMode.Bottom);

    private Button? _button;
    private Flyout? _flyout;

    /// <summary>
    ///     Gets or sets the current color.
    /// </summary>
    public Color Color
    {
        get => GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    /// <summary>
    ///     Gets or sets a boolean indicating whether the user can change the alpha channel.
    /// </summary>
    public bool IsAlphaEnabled
    {
        get => GetValue(IsAlphaEnabledProperty);
        set => SetValue(IsAlphaEnabledProperty, value);
    }

    /// <summary>
    ///     Gets or sets the desired flyout placement.
    /// </summary>
    public PlacementMode FlyoutPlacement
    {
        get => GetValue(FlyoutPlacementProperty);
        set => SetValue(FlyoutPlacementProperty, value);
    }

    /// <summary>
    ///     Raised when the flyout opens.
    /// </summary>
    public event TypedEventHandler<ColorPickerButton, EventArgs>? FlyoutOpened;

    /// <summary>
    ///     Raised when the flyout closes.
    /// </summary>
    public event TypedEventHandler<ColorPickerButton, EventArgs>? FlyoutClosed;

    private void OnButtonClick(object? sender, RoutedEventArgs e)
    {
        if (_flyout != null)
            return;

        ColorView colorView = new()
        {
            Color = Color,
            IsAlphaEnabled = IsAlphaEnabled,
            IsAlphaVisible = IsAlphaEnabled,
            ColorSpectrumShape = ColorSpectrumShape.Ring
        };
        Flyout flyout = new() {Content = colorView, Placement = FlyoutPlacement};
        flyout.FlyoutPresenterClasses.Add("color-picker-presenter");

        colorView.ColorChanged += ColorViewOnColorChanged;
        flyout.Closed += FlyoutOnClosed;

        _flyout = flyout;
        flyout.ShowAt(this);
        FlyoutOpened?.Invoke(this, EventArgs.Empty);

        void ColorViewOnColorChanged(object? changedSender, ColorChangedEventArgs args)
        {
            SetCurrentValue(ColorProperty, args.NewColor);
        }

        void FlyoutOnClosed(object? closedSender, EventArgs closedEventArgs)
        {
            colorView.ColorChanged -= ColorViewOnColorChanged;
            flyout.Closed -= FlyoutOnClosed;
            _flyout = null;
            FlyoutClosed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_button != null)
            _button.Click -= OnButtonClick;
        base.OnApplyTemplate(e);
        _button = e.NameScope.Find<Button>("MainButton");
        if (_button != null)
            _button.Click += OnButtonClick;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _flyout?.Hide();
        base.OnDetachedFromVisualTree(e);
    }
}
