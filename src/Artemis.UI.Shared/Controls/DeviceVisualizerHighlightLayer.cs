using Avalonia.Controls;
using Avalonia.Media;

namespace Artemis.UI.Shared;

/// <summary>
///     Draws the outlines of the highlighted LEDs of a <see cref="DeviceVisualizer" /> with a glow around them.
/// </summary>
/// <remarks>
///     A separate visual because effects apply to a whole visual, the glow would otherwise blur the entire device. Effects
///     don't show in <c>RenderTargetBitmap</c> captures.
/// </remarks>
internal class DeviceVisualizerHighlightLayer : Control
{
    private readonly DeviceVisualizer _visualizer;

    public DeviceVisualizerHighlightLayer(DeviceVisualizer visualizer)
    {
        _visualizer = visualizer;
        IsHitTestVisible = false;
        UpdateGlow(visualizer.HighlightColor);
    }

    /// <summary>
    ///     Sets the color of the glow.
    /// </summary>
    public void UpdateGlow(Color color)
    {
        Effect = new DropShadowEffect {OffsetX = 0, OffsetY = 0, BlurRadius = 12, Color = color, Opacity = 1};
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        _visualizer.RenderHighlightOutlines(context);
    }
}
