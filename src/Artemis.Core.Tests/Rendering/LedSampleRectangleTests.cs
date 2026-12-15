using SkiaSharp;

namespace Artemis.Core.Tests.Rendering;

/// <summary>
///     Which canvas pixels are sampled for an LED, see <see cref="LedSampleRectangle" />.
/// </summary>
public class LedSampleRectangleTests
{
    [Fact]
    public void Rectangle_IsScaledToCanvasPixels()
    {
        LedSampleRectangle.Create(new SKRect(40, 76, 58, 94), 0.5f, 100, 100).ShouldBe(new SKRectI(20, 38, 29, 47));
    }

    [Fact]
    public void Rectangle_AtFullScale_IsUnchanged()
    {
        LedSampleRectangle.Create(new SKRect(40, 76, 58, 94), 1f, 100, 100).ShouldBe(new SKRectI(40, 76, 58, 94));
    }

    [Fact]
    public void HalfPixels_AreRoundedAwayFromZero()
    {
        // 3 * 0.5 = 1.5 and 7 * 0.5 = 3.5
        LedSampleRectangle.Create(new SKRect(3, 3, 7, 7), 0.5f, 100, 100).ShouldBe(new SKRectI(2, 2, 4, 4));
    }

    [Fact]
    public void RectangleSmallerThanAPixel_SamplesOnePixel()
    {
        LedSampleRectangle.Create(new SKRect(10, 10, 10.4f, 10.4f), 1f, 100, 100).ShouldBe(new SKRectI(10, 10, 11, 11));
    }

    [Fact]
    public void RectanglePartlyOutsideTheCanvas_IsClamped()
    {
        LedSampleRectangle.Create(new SKRect(-10, 90, 10, 110), 1f, 100, 100).ShouldBe(new SKRectI(0, 90, 10, 100));
    }

    [Fact]
    public void RectangleStartingOnTheLastPixel_SamplesThatPixel()
    {
        LedSampleRectangle.Create(new SKRect(99.6f, 99.6f, 105, 105), 1f, 100, 100).ShouldBe(new SKRectI(99, 99, 100, 100));
    }

    [Theory]
    [InlineData(-20, -20, -10, -10)]
    [InlineData(100, 10, 110, 20)]
    [InlineData(10, 100, 20, 110)]
    public void RectangleOutsideTheCanvas_IsEmpty(float left, float top, float right, float bottom)
    {
        SKRectI rectangle = LedSampleRectangle.Create(new SKRect(left, top, right, bottom), 1f, 100, 100);

        (rectangle.Width <= 0 || rectangle.Height <= 0).ShouldBeTrue();
    }
}
