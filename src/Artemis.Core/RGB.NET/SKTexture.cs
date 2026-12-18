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
internal sealed class SKTexture : IDisposable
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
    ///     Samples the colors of the given LEDs of one device into <paramref name="colors" />, in the same order, and puts the
    ///     Artemis LED of each into <paramref name="artemisLeds" />. LEDs this texture doesn't know keep their color and get
    ///     <see langword="null" />.
    /// </summary>
    internal void Sample(LedCollection leds, Span<Color> colors, Span<ArtemisLed?> artemisLeds)
    {
        LedSamples samples = _leds;
        if (!_hasPixels)
        {
            artemisLeds.Clear();
            return;
        }

        RefImage<ColorBGRA> image = RefImage<ColorBGRA>.Wrap(_pixels, _pixelInfo.Width, _pixelInfo.Height, _pixelInfo.RowBytes);
        for (int i = 0; i < leds.Count; i++)
        {
            if (samples.Indices.TryGetValue(leds[i], out int index))
            {
                colors[i] = samples.Sampler.Sample(image, index);
                artemisLeds[i] = samples.ArtemisLeds[index];
            }
            else
                artemisLeds[i] = null;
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
        List<ArtemisLed> artemisLeds = [];
        foreach (ArtemisDevice artemisDevice in devices)
        {
            // Sample the same render-grid-aligned rectangle that layers use to clip and draw the LED
            foreach (ArtemisLed artemisLed in artemisDevice.Leds)
            {
                SKRectI rectangle = LedSampleRectangle.Create(artemisLed.AbsoluteRectangle, RenderScale, _pixelInfo.Width, _pixelInfo.Height);
                if (indices.TryGetValue(artemisLed.RgbLed, out int index))
                {
                    rectangles[index] = rectangle;
                    artemisLeds[index] = artemisLed;
                }
                else
                {
                    indices[artemisLed.RgbLed] = rectangles.Count;
                    rectangles.Add(rectangle);
                    artemisLeds.Add(artemisLed);
                }
            }
        }

        return new LedSamples(indices, new LedColorSampler(rectangles.ToArray()), artemisLeds.ToArray());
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

    // Replaced together so a frame never mixes LEDs of two device states
    private sealed record LedSamples(Dictionary<Led, int> Indices, LedColorSampler Sampler, ArtemisLed[] ArtemisLeds);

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
    ///     Gets the size and format of <see cref="Pixels" />
    /// </summary>
    public SKImageInfo PixelInfo => _pixelInfo;

    /// <summary>
    ///     Gets the pixels of the last frame, or an empty span if it could not be read back
    /// </summary>
    public ReadOnlySpan<byte> Pixels => _hasPixels ? _pixels : ReadOnlySpan<byte>.Empty;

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
