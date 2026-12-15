using System;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core;

/// <summary>
///     Provides data about a frame that finished rendering: a read-only view of the canvas the LED colors were sampled from
/// </summary>
/// <remarks>
///     The frame is only valid while the event is handled. Copy what you need, don't keep the event args or the pixels.
/// </remarks>
public class FrameRenderedEventArgs : EventArgs
{
    internal FrameRenderedEventArgs(SKTexture texture, RGBSurface rgbSurface)
    {
        Texture = texture;
        RgbSurface = rgbSurface;
    }

    /// <summary>
    ///     Gets the size and format of <see cref="Pixels" />: BGRA, 8 bits per channel, premultiplied alpha
    /// </summary>
    public SKImageInfo ImageInfo => Texture.PixelInfo;

    /// <summary>
    ///     Gets the scale of the canvas relative to the surface, in canvas pixels per surface unit
    /// </summary>
    public float RenderScale => Texture.RenderScale;

    /// <summary>
    ///     Gets the number of bytes of one row of <see cref="Pixels" />
    /// </summary>
    public int RowBytes => Texture.PixelInfo.RowBytes;

    /// <summary>
    ///     Gets the pixels of the frame in the format of <see cref="ImageInfo" />, or an empty span if the frame could not be
    ///     read back from the graphics context
    /// </summary>
    public ReadOnlySpan<byte> Pixels => Texture.Pixels;

    /// <summary>
    ///     Gets the RGB surface used to render this frame
    /// </summary>
    public RGBSurface RgbSurface { get; }

    internal SKTexture Texture { get; }

    /// <summary>
    ///     Copies the frame into a new image
    /// </summary>
    /// <returns>The image, or <see langword="null" /> if the frame has no pixels.</returns>
    public SKImage? Snapshot()
    {
        ReadOnlySpan<byte> pixels = Pixels;
        return pixels.IsEmpty ? null : SKImage.FromPixelCopy(ImageInfo, pixels, RowBytes);
    }
}