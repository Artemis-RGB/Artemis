using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Section;

/// <summary>
///     Shows its child, or folds it away by shrinking to nothing while fading out.
/// </summary>
/// <remarks>
///     Only animates once loaded, so content that starts out folded doesn't fold away in front of the user.
/// </remarks>
public class FoldPanel : Decorator
{
    /// <summary>
    ///     Defines the <see cref="IsFolded" /> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsFoldedProperty = AvaloniaProperty.Register<FoldPanel, bool>(nameof(IsFolded));

    /// <summary>
    ///     Defines the <see cref="OpenAmount" /> property.
    /// </summary>
    public static readonly StyledProperty<double> OpenAmountProperty = AvaloniaProperty.Register<FoldPanel, double>(nameof(OpenAmount), 1);

    static FoldPanel()
    {
        AffectsMeasure<FoldPanel>(OpenAmountProperty);
        ClipToBoundsProperty.OverrideDefaultValue<FoldPanel>(true);
        IsFoldedProperty.Changed.AddClassHandler<FoldPanel>((panel, _) => panel.OpenAmount = panel.IsFolded ? 0 : 1);
        OpenAmountProperty.Changed.AddClassHandler<FoldPanel>((panel, _) =>
        {
            panel.Opacity = panel.OpenAmount;
            panel.IsHitTestVisible = panel.OpenAmount > 0.5;
        });
    }

    /// <summary>
    ///     Gets or sets a value indicating whether the child is folded away.
    /// </summary>
    public bool IsFolded
    {
        get => GetValue(IsFoldedProperty);
        set => SetValue(IsFoldedProperty, value);
    }

    /// <summary>
    ///     Gets or sets how far the child is shown, from 0 when folded to 1 when open.
    /// </summary>
    public double OpenAmount
    {
        get => GetValue(OpenAmountProperty);
        set => SetValue(OpenAmountProperty, value);
    }

    /// <inheritdoc />
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        Transitions ??=
        [
            new DoubleTransition {Property = OpenAmountProperty, Duration = TimeSpan.FromMilliseconds(250), Easing = new SplineEasing(0.2, 0.8, 0.2, 1)}
        ];
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        Size size = base.MeasureOverride(availableSize);
        return new Size(size.Width, size.Height * OpenAmount);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        // The child keeps its full height and gets clipped, so it slides away instead of squashing
        Child?.Arrange(new Rect(Padding.Left, Padding.Top, Math.Max(0, finalSize.Width - Padding.Left - Padding.Right), Child.DesiredSize.Height));
        return finalSize;
    }
}
