using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Tests.Rendering;

/// <summary>
///     The read-only view of a rendered frame that <see cref="Services.IRenderService.FrameRendered" /> hands out.
/// </summary>
public class FrameRenderedTests : RenderTestBase
{
    [Fact]
    public void Frame_IsPremultipliedBgraInTheSizeOfTheCanvas()
    {
        SKImageInfo info = default;
        int rowBytes = 0;
        int pixelCount = 0;
        Harness.FrameRendered += (_, e) =>
        {
            info = e.ImageInfo;
            rowBytes = e.RowBytes;
            pixelCount = e.Pixels.Length;
        };

        using RenderFrame frame = RenderRedA();

        SKTexture texture = Harness.LastTexture.ShouldNotBeNull();
        info.Width.ShouldBe(texture.ImageInfo.Width);
        info.Height.ShouldBe(texture.ImageInfo.Height);
        info.ColorType.ShouldBe(SKColorType.Bgra8888);
        info.AlphaType.ShouldBe(SKAlphaType.Premul);
        rowBytes.ShouldBeGreaterThanOrEqualTo(info.Width * 4);
        pixelCount.ShouldBe(rowBytes * info.Height);
    }

    [Fact]
    public void Pixels_AreTheRenderedCanvas()
    {
        byte[] pixel = [];
        Harness.FrameRendered += (_, e) =>
        {
            SKPointI center = CenterOfA(e.RenderScale);
            pixel = e.Pixels.Slice(center.Y * e.RowBytes + center.X * 4, 4).ToArray();
        };

        using RenderFrame frame = RenderRedA();

        // BGRA
        pixel.ShouldBe(new byte[] {0, 0, 255, 255});
    }

    [Fact]
    public void Snapshot_KeepsTheFrameAfterTheNextOne()
    {
        SKImage? snapshot = null;
        float renderScale = 0;
        Harness.FrameRendered += (_, e) =>
        {
            snapshot ??= e.Snapshot();
            renderScale = e.RenderScale;
        };

        RenderRedA().Dispose();
        Harness.Render(_ => { }).Dispose();

        using SKImage image = snapshot.ShouldNotBeNull();
        using SKBitmap bitmap = SKBitmap.FromImage(image);
        SKPointI center = CenterOfA(renderScale);
        bitmap.GetPixel(center.X, center.Y).ShouldBeColor(SKColors.Red);
    }

    [Fact]
    public void FrameRendered_IsRaisedAfterTheLedsGotTheirColors()
    {
        SKColor renderedColor = SKColors.Empty;
        Harness.FrameRendered += (_, _) => renderedColor = Led(LedId.Keyboard_A).RenderedColor;

        using RenderFrame frame = RenderRedA();

        renderedColor.ShouldBeColor(SKColors.Red);
    }

    private SKPointI CenterOfA(float renderScale)
    {
        SKRect rectangle = Led(LedId.Keyboard_A).AbsoluteRectangle;
        return new SKPointI((int) (rectangle.MidX * renderScale), (int) (rectangle.MidY * renderScale));
    }

    private RenderFrame RenderRedA()
    {
        return Harness.Render(canvas =>
        {
            using SKPaint paint = new() {Color = SKColors.Red};
            canvas.DrawRect(Led(LedId.Keyboard_A).AbsoluteRectangle, paint);
        });
    }
}
