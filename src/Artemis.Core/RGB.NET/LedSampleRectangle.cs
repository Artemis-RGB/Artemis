using System;
using SkiaSharp;

namespace Artemis.Core;

/// <summary>
///     Calculates which canvas pixels are sampled for an LED.
/// </summary>
internal static class LedSampleRectangle
{
    /// <summary>
    ///     Creates the rectangle of canvas pixels to sample for an LED: its rectangle on the surface times the render scale,
    ///     rounded away from zero, clamped to the canvas and at least one pixel in size. LEDs entirely outside the canvas get
    ///     an empty rectangle.
    /// </summary>
    /// <param name="boundary">
    ///     The LED's rectangle on the surface, snapped to the render grid like
    ///     <see cref="ArtemisLed.AbsoluteRectangle" /> so the sampled pixels are exactly the ones layers draw the LED into
    /// </param>
    /// <param name="scale">The render scale</param>
    /// <param name="width">The width of the canvas in pixels</param>
    /// <param name="height">The height of the canvas in pixels</param>
    public static SKRectI Create(SKRect boundary, float scale, int width, int height)
    {
        (int left, int right) = ScaleSpan(boundary.Left, boundary.Width, scale, width);
        (int top, int bottom) = ScaleSpan(boundary.Top, boundary.Height, scale, height);
        return new SKRectI(left, top, right, bottom);
    }

    private static (int Start, int End) ScaleSpan(float location, float size, float scale, int max)
    {
        float start = location * scale;
        float end = (location + size) * scale;
        if (end <= 0 || start >= max)
            return (0, 0);

        // Always sample at least one pixel
        int startPixel = Math.Clamp(start.RoundToInt(), 0, max - 1);
        int endPixel = Math.Clamp(end.RoundToInt(), startPixel + 1, max);
        return (startPixel, endPixel);
    }
}
