using System;
using System.Collections.Generic;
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

        ImageInfo = new SKImageInfo(width, height);
        Surface = graphicsContext == null
            ? SKSurface.Create(ImageInfo)
            : SKSurface.Create(graphicsContext.GraphicsContext, true, ImageInfo);
        Canvas = Surface.Canvas;
        _readback = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul));

        List<SKRectI> rectangles = [];
        foreach (ArtemisDevice artemisDevice in devices)
        {
            // Sample the same render-grid-aligned rectangle that layers use to clip and draw the LED
            foreach (ArtemisLed artemisLed in artemisDevice.Leds)
            {
                SKRectI rectangle = LedSampleRectangle.Create(artemisLed.AbsoluteRectangle, scale, width, height);
                if (_ledIndices.TryGetValue(artemisLed.RgbLed, out int index))
                    rectangles[index] = rectangle;
                else
                {
                    _ledIndices[artemisLed.RgbLed] = rectangles.Count;
                    rectangles.Add(rectangle);
                }
            }
        }

        _sampler = new LedColorSampler(rectangles.ToArray());
    }

    #endregion

    internal Color GetColorAtRenderTarget(in RenderTarget renderTarget)
    {
        if (!_hasPixels) return Color.Transparent;

        int index = _ledIndices[renderTarget.Led];
        return _sampler.Sample(_readback.GetPixelSpan(), _readback.Width, _readback.Height, _readback.RowBytes, index).ToColor();
    }

    /// <inheritdoc />
    ~SKTexture()
    {
        Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _hasPixels = false;
        _readback.Dispose();
        Surface.Dispose();
        GC.SuppressFinalize(this);
    }

    #region Methods

    /// <summary>
    ///     Invalidates the texture
    /// </summary>
    public void Invalidate()
    {
        IsInvalid = true;
    }

    internal void CopyPixelData()
    {
        _hasPixels = Surface.ReadPixels(_readback.Info, _readback.GetPixels(), _readback.RowBytes, 0, 0);
    }

    #endregion

    #region Properties & Fields

    private readonly SKBitmap _readback;
    private bool _hasPixels;
    private readonly Dictionary<Led, int> _ledIndices = [];
    private readonly LedColorSampler _sampler;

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
