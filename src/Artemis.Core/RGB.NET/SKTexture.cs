using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Artemis.Core.SkiaSharp;
using HPPH;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core;

/// <summary>
///     Represents the SkiaSharp canvas Artemis renders to and the LED colors are sampled from
/// </summary>
public sealed class SKTexture : IDisposable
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

    /// <summary>
    ///     Samples the colors of the given LEDs of one device into <paramref name="colors" />, in the same order. LEDs this
    ///     texture doesn't know are left as they are.
    /// </summary>
    internal void Sample(LedCollection leds, Span<Color> colors)
    {
        if (!_hasPixels) return;

        LedSamples samples = _leds;
        for (int i = 0; i < leds.Count; i++)
        {
            if (!samples.Indices.TryGetValue(leds[i], out int index))
                continue;

            // The pixels are premultiplied, so their average is the canvas composited over black. It's handed over as opaque,
            // otherwise RGB.NET would apply the alpha a second time.
            ColorBGRA color = samples.Sampler.Sample(_pixels, _pixelInfo.Width, _pixelInfo.Height, _pixelInfo.RowBytes, index);
            colors[i] = Color.FromArgb(byte.MaxValue, color.R, color.G, color.B);
        }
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

    /// <summary>
    ///     Gets the size of the texture in pixels
    /// </summary>
    public Size Size { get; }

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
