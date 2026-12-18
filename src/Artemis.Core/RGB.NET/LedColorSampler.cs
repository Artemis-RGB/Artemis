using System;
using HPPH;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core;

/// <summary>
///     Samples the colors of a fixed set of LEDs from the premultiplied BGRA pixels of the canvas: every LED gets the average
///     of the pixels in its rectangle, see <see cref="LedSampleRectangle" />.
/// </summary>
/// <remarks>
///     The pixels are premultiplied, so their average is the canvas composited over black. Colors are therefore returned
///     opaque, otherwise RGB.NET would apply the alpha a second time. They aren't rounded, RGB.NET rounds once when it writes
///     the device.
/// </remarks>
internal sealed class LedColorSampler
{
    private readonly SKRectI[] _rectangles;

    /// <param name="rectangles">The rectangle of pixels to sample for each LED, in the order the colors are returned in</param>
    public LedColorSampler(SKRectI[] rectangles)
    {
        _rectangles = rectangles;
    }

    /// <summary>
    ///     Gets the number of LEDs this sampler samples
    /// </summary>
    public int Count => _rectangles.Length;

    /// <summary>
    ///     Samples the color of every LED into <paramref name="colors" />
    /// </summary>
    /// <param name="image">The pixels of the canvas</param>
    /// <param name="colors">Receives the color of each LED, must be at least <see cref="Count" /> long</param>
    public void SampleAll(RefImage<ColorBGRA> image, Span<Color> colors)
    {
        if (colors.Length < _rectangles.Length)
            throw new ArgumentException($"Needs room for {_rectangles.Length} colors", nameof(colors));

        for (int i = 0; i < _rectangles.Length; i++)
            colors[i] = Average(image, _rectangles[i]);
    }

    /// <summary>
    ///     Samples the color of a single LED
    /// </summary>
    /// <param name="image">The pixels of the canvas</param>
    /// <param name="index">The index of the LED</param>
    public Color Sample(RefImage<ColorBGRA> image, int index)
    {
        return Average(image, _rectangles[index]);
    }

    /// <summary>
    ///     Averages the color channels of the pixels in <paramref name="rectangle" /> into an opaque color. The part of the
    ///     rectangle outside the image is ignored, an empty result is black.
    /// </summary>
    internal static Color Average(RefImage<ColorBGRA> image, SKRectI rectangle)
    {
        int left = Math.Max(0, rectangle.Left);
        int top = Math.Max(0, rectangle.Top);
        int right = Math.Min(image.Width, rectangle.Right);
        int bottom = Math.Min(image.Height, rectangle.Bottom);
        if (left >= right || top >= bottom)
            return new Color(1f, 0f, 0f, 0f);

        ColorSum sum = image[left, top, right - left, bottom - top].Sum();
        float factor = 1f / ((right - left) * (bottom - top) * 255f);
        return new Color(1f, sum.R * factor, sum.G * factor, sum.B * factor);
    }
}
