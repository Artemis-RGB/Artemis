using System;
using HPPH;
using SkiaSharp;

namespace Artemis.Core;

/// <summary>
///     Samples the colors of a fixed set of LEDs from a BGRA pixel buffer: every LED gets the average of the pixels in its
///     rectangle, see <see cref="LedSampleRectangle" />.
/// </summary>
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
    /// <param name="pixels">The pixels, 4 bytes per pixel in BGRA order</param>
    /// <param name="width">The width of the image in pixels</param>
    /// <param name="height">The height of the image in pixels</param>
    /// <param name="rowBytes">The number of bytes between the start of two rows</param>
    /// <param name="colors">Receives the color of each LED, must be at least <see cref="Count" /> long</param>
    public void SampleAll(ReadOnlySpan<byte> pixels, int width, int height, int rowBytes, Span<ColorBGRA> colors)
    {
        if (colors.Length < _rectangles.Length)
            throw new ArgumentException($"Needs room for {_rectangles.Length} colors", nameof(colors));

        for (int i = 0; i < _rectangles.Length; i++)
            colors[i] = Average(pixels, width, height, rowBytes, _rectangles[i]);
    }

    /// <summary>
    ///     Samples the color of a single LED
    /// </summary>
    /// <param name="pixels">The pixels, 4 bytes per pixel in BGRA order</param>
    /// <param name="width">The width of the image in pixels</param>
    /// <param name="height">The height of the image in pixels</param>
    /// <param name="rowBytes">The number of bytes between the start of two rows</param>
    /// <param name="index">The index of the LED</param>
    public ColorBGRA Sample(ReadOnlySpan<byte> pixels, int width, int height, int rowBytes, int index)
    {
        return Average(pixels, width, height, rowBytes, _rectangles[index]);
    }

    /// <summary>
    ///     Averages every channel of the pixels in <paramref name="rectangle" />, rounded to the nearest value (ties to even).
    ///     The part of the rectangle outside the image is ignored, an empty result is transparent black.
    /// </summary>
    internal static ColorBGRA Average(ReadOnlySpan<byte> pixels, int width, int height, int rowBytes, SKRectI rectangle)
    {
        int left = Math.Max(0, rectangle.Left);
        int top = Math.Max(0, rectangle.Top);
        int right = Math.Min(width, rectangle.Right);
        int bottom = Math.Min(height, rectangle.Bottom);
        if (left >= right || top >= bottom)
            return default;

        long blue = 0;
        long green = 0;
        long red = 0;
        long alpha = 0;
        for (int y = top; y < bottom; y++)
        {
            ReadOnlySpan<byte> row = pixels.Slice(y * rowBytes + left * 4, (right - left) * 4);
            for (int x = 0; x < row.Length; x += 4)
            {
                blue += row[x];
                green += row[x + 1];
                red += row[x + 2];
                alpha += row[x + 3];
            }
        }

        float count = (right - left) * (bottom - top);
        return new ColorBGRA(
            (byte) MathF.Round(blue / count),
            (byte) MathF.Round(green / count),
            (byte) MathF.Round(red / count),
            (byte) MathF.Round(alpha / count));
    }
}
