using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Artemis.Core.SkiaSharp;
using HPPH;
using RGB.NET.Core;
using RGB.NET.Presets.Extensions;
using SkiaSharp;

namespace Artemis.Core;

/// <summary>
///     Represents a SkiaSharp-based RGB.NET PixelTexture
/// </summary>
public sealed class SKTexture : ITexture, IDisposable
{
    #region Constructors

    internal SKTexture(IManagedGraphicsContext? graphicsContext, int width, int height, float scale, IReadOnlyCollection<ArtemisDevice> devices)
    {
        RenderScale = scale;
        Size = new Size(width, height);

        // The pixels LEDs are sampled from. Software rendering draws straight into them, a GPU surface is read back into them
        // after every frame. The array is pinned for its lifetime so Skia can hold on to its address
        _pixelInfo = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        _pixels = GC.AllocateArray<byte>(_pixelInfo.RowBytes * height, pinned: true);
        _pixelsAddress = Marshal.UnsafeAddrOfPinnedArrayElement(_pixels, 0);

        if (graphicsContext == null)
        {
            ImageInfo = _pixelInfo;
            Surface = SKSurface.Create(ImageInfo, _pixelsAddress, _pixelInfo.RowBytes);
            _isRaster = true;
        }
        else
        {
            ImageInfo = new SKImageInfo(width, height);
            Surface = SKSurface.Create(graphicsContext.GraphicsContext, true, ImageInfo);
        }

        Canvas = Surface.Canvas;

        _leds = CreateLedSamples(devices);
    }

    #endregion

    internal Color GetColorAtRenderTarget(in RenderTarget renderTarget)
    {
        if (!_hasPixels) return Color.Transparent;

        LedSamples leds = _leds;
        int index = leds.Indices[renderTarget.Led];
        ColorBGRA color = leds.Sampler.Sample(_pixels, _pixelInfo.Width, _pixelInfo.Height, _pixelInfo.RowBytes, index);
        return Unpremultiply(color).ToColor();
    }

    /// <summary>
    ///     Turns an average of premultiplied pixels back into a straight color, as RGB.NET 3 expects. For opaque pixels, which
    ///     is all of them unless a blend mode cleared part of the canvas, both are the same.
    /// </summary>
    internal static ColorBGRA Unpremultiply(ColorBGRA color)
    {
        if (color.A == byte.MaxValue)
            return color;
        if (color.A == 0)
            return default;

        return new ColorBGRA(Unpremultiply(color.B, color.A), Unpremultiply(color.G, color.A), Unpremultiply(color.R, color.A), color.A);
    }

    private static byte Unpremultiply(byte value, byte alpha)
    {
        return (byte) Math.Min(byte.MaxValue, (value * byte.MaxValue + alpha / 2) / alpha);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _hasPixels = false;
        Surface.Dispose();
    }

    #region Methods

    /// <summary>
    ///     Invalidates the texture
    /// </summary>
    public void Invalidate()
    {
        IsInvalid = true;
    }

    /// <summary>
    ///     Replaces the LEDs sampled from the canvas, keeping the canvas itself
    /// </summary>
    internal void UpdateLeds(IReadOnlyCollection<ArtemisDevice> devices)
    {
        _leds = CreateLedSamples(devices);
    }

    private LedSamples CreateLedSamples(IReadOnlyCollection<ArtemisDevice> devices)
    {
        Dictionary<Led, int> indices = [];
        List<SKRectI> rectangles = [];
        foreach (ArtemisDevice artemisDevice in devices)
        {
            // Sample the same render-grid-aligned rectangle that layers use to clip and draw the LED
            foreach (ArtemisLed artemisLed in artemisDevice.Leds)
            {
                SKRectI rectangle = LedSampleRectangle.Create(artemisLed.AbsoluteRectangle, RenderScale, _pixelInfo.Width, _pixelInfo.Height);
                if (indices.TryGetValue(artemisLed.RgbLed, out int index))
                    rectangles[index] = rectangle;
                else
                {
                    indices[artemisLed.RgbLed] = rectangles.Count;
                    rectangles.Add(rectangle);
                }
            }
        }

        return new LedSamples(indices, new LedColorSampler(rectangles.ToArray()));
    }

    internal void CopyPixelData()
    {
        // A software surface draws into the pixels directly
        _hasPixels = _isRaster || Surface.ReadPixels(_pixelInfo, _pixelsAddress, _pixelInfo.RowBytes, 0, 0);
    }

    #endregion

    #region Properties & Fields

    private readonly SKImageInfo _pixelInfo;
    private readonly byte[] _pixels;
    private readonly IntPtr _pixelsAddress;
    private readonly bool _isRaster;
    private bool _hasPixels;
    private LedSamples _leds;

    // Indices and sampler are replaced together so a frame never mixes LEDs of two device states
    private sealed record LedSamples(Dictionary<Led, int> Indices, LedColorSampler Sampler);

    /// <inheritdoc />
    public Size Size { get; }
    /// <inheritdoc />
    public Color this[Point point] => Color.Transparent;
    /// <inheritdoc />
    public Color this[Rectangle rectangle] => Color.Transparent;

    /// <summary>
    ///     Gets the SKBitmap backing this texture
    /// </summary>
    public SKSurface Surface { get; }

    // Cached because every SKSurface.Canvas read goes through SkiaSharp's global handle lookup, which takes a lock
    internal SKCanvas Canvas { get; }

    /// <summary>
    ///     Gets the image info used to create the <see cref="Surface" />
    /// </summary>
    public SKImageInfo ImageInfo { get; }

    /// <summary>
    ///     Gets the render scale of the texture
    /// </summary>
    public float RenderScale { get; }

    /// <summary>
    ///     Gets a boolean indicating whether <see cref="Invalidate" /> has been called on this texture, indicating it should
    ///     be replaced
    /// </summary>
    public bool IsInvalid { get; private set; }

    #endregion
}
