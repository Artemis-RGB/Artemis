using HPPH;
using SkiaSharp;

namespace Artemis.Core.Tests.Rendering;

/// <summary>
///     How LED colors are averaged from the canvas pixels, see <see cref="LedColorSampler" />.
/// </summary>
public class LedColorSamplerTests
{
    private const int Width = 64;
    private const int Height = 48;
    // Rows are padded, the padding is filled with white so reading it would show up in the averages
    private const int RowBytes = Width * 4 + 12;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SampleAll_MatchesAReferenceAverage_OnRandomImages(int seed)
    {
        Random random = new(seed);
        byte[] pixels = CreateImage(random);
        SKRectI[] rectangles = Enumerable.Range(0, 200).Select(_ => RandomRectangle(random)).ToArray();
        LedColorSampler sampler = new(rectangles);
        ColorBGRA[] colors = new ColorBGRA[rectangles.Length];

        sampler.SampleAll(pixels, Width, Height, RowBytes, colors);

        for (int i = 0; i < rectangles.Length; i++)
        {
            colors[i].ShouldBe(ReferenceAverage(pixels, rectangles[i]), $"rectangle {rectangles[i]}");
            sampler.Sample(pixels, Width, Height, RowBytes, i).ShouldBe(colors[i]);
        }
    }

    [Fact]
    public void OnePixelRectangle_IsThatPixel()
    {
        byte[] pixels = CreateImage(new Random(4));
        int offset = 7 * RowBytes + 5 * 4;

        ColorBGRA color = LedColorSampler.Average(pixels, Width, Height, RowBytes, new SKRectI(5, 7, 6, 8));

        color.ShouldBe(new ColorBGRA(pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]));
    }

    [Fact]
    public void LastPixelOfTheImage_CanBeSampled()
    {
        byte[] pixels = CreateImage(new Random(5));
        int offset = (Height - 1) * RowBytes + (Width - 1) * 4;

        ColorBGRA color = LedColorSampler.Average(pixels, Width, Height, RowBytes, new SKRectI(Width - 1, Height - 1, Width, Height));

        color.ShouldBe(new ColorBGRA(pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]));
    }

    [Fact]
    public void RectanglePartlyOutsideTheImage_OnlyAveragesThePixelsInside()
    {
        byte[] pixels = CreateImage(new Random(6));

        ColorBGRA color = LedColorSampler.Average(pixels, Width, Height, RowBytes, new SKRectI(Width - 3, -5, Width + 10, 4));

        color.ShouldBe(ReferenceAverage(pixels, new SKRectI(Width - 3, 0, Width, 4)));
    }

    [Theory]
    [InlineData(10, 10, 10, 20)]
    [InlineData(10, 10, 20, 10)]
    [InlineData(-10, -10, 0, 0)]
    [InlineData(Width, 0, Width + 5, 5)]
    [InlineData(0, Height, 5, Height + 5)]
    public void EmptyRectangleOrRectangleOutsideTheImage_IsTransparentBlack(int left, int top, int right, int bottom)
    {
        byte[] pixels = CreateImage(new Random(7));

        LedColorSampler.Average(pixels, Width, Height, RowBytes, new SKRectI(left, top, right, bottom)).ShouldBe(default(ColorBGRA));
    }

    [Theory]
    [InlineData(1, 2, 2)]
    [InlineData(2, 3, 2)]
    [InlineData(1, 1, 1)]
    public void Averages_AreRoundedToTheNearestEvenValueOnTies(byte first, byte second, byte expected)
    {
        byte[] pixels = new byte[RowBytes * Height];
        pixels.AsSpan(0, 4).Fill(first);
        pixels.AsSpan(4, 4).Fill(second);

        LedColorSampler.Average(pixels, Width, Height, RowBytes, new SKRectI(0, 0, 2, 1)).ShouldBe(new ColorBGRA(expected, expected, expected, expected));
    }

    [Fact]
    public void SampleAll_WithTooFewColors_Throws()
    {
        LedColorSampler sampler = new([new SKRectI(0, 0, 1, 1), new SKRectI(1, 1, 2, 2)]);

        Should.Throw<ArgumentException>(() => sampler.SampleAll(new byte[RowBytes * Height], Width, Height, RowBytes, new ColorBGRA[1]));
    }

    private static byte[] CreateImage(Random random)
    {
        byte[] pixels = new byte[RowBytes * Height];
        random.NextBytes(pixels);
        for (int y = 0; y < Height; y++)
            pixels.AsSpan(y * RowBytes + Width * 4, RowBytes - Width * 4).Fill(255);
        return pixels;
    }

    private static SKRectI RandomRectangle(Random random)
    {
        // Mostly inside the image, some partly or entirely outside, some a single pixel
        int left = random.Next(-8, Width + 4);
        int top = random.Next(-8, Height + 4);
        int width = random.Next(0, 4) == 0 ? 1 : random.Next(1, 24);
        int height = random.Next(0, 4) == 0 ? 1 : random.Next(1, 24);
        return SKRectI.Create(left, top, width, height);
    }

    private static ColorBGRA ReferenceAverage(byte[] pixels, SKRectI rectangle)
    {
        SKRectI inside = SKRectI.Intersect(rectangle, new SKRectI(0, 0, Width, Height));
        if (inside.IsEmpty)
            return default;

        double[] sums = new double[4];
        for (int y = inside.Top; y < inside.Bottom; y++)
        for (int x = inside.Left; x < inside.Right; x++)
        for (int channel = 0; channel < 4; channel++)
            sums[channel] += pixels[y * RowBytes + x * 4 + channel];

        int count = inside.Width * inside.Height;
        byte Channel(int channel) => (byte) Math.Round(sums[channel] / count, MidpointRounding.ToEven);
        return new ColorBGRA(Channel(0), Channel(1), Channel(2), Channel(3));
    }
}
