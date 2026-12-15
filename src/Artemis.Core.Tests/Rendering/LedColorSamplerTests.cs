using HPPH;
using RGB.NET.Core;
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
    // Averages are returned unrounded, so they must match the exact average up to float precision (in byte steps)
    private const double Precision = 0.001;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SampleAll_MatchesTheExactAverage_OnRandomImages(int seed)
    {
        Random random = new(seed);
        byte[] pixels = CreateImage(random);
        SKRectI[] rectangles = Enumerable.Range(0, 200).Select(_ => RandomRectangle(random)).ToArray();
        LedColorSampler sampler = new(rectangles);
        Color[] colors = new Color[rectangles.Length];

        sampler.SampleAll(Wrap(pixels), colors);

        for (int i = 0; i < rectangles.Length; i++)
        {
            ShouldBeAverage(colors[i], ReferenceAverage(pixels, rectangles[i]), $"rectangle {rectangles[i]}");
            sampler.Sample(Wrap(pixels), i).ShouldBe(colors[i]);
        }
    }

    [Fact]
    public void OnePixelRectangle_IsThatPixel()
    {
        byte[] pixels = CreateImage(new Random(4));
        int offset = 7 * RowBytes + 5 * 4;

        Color color = LedColorSampler.Average(Wrap(pixels), new SKRectI(5, 7, 6, 8));

        ShouldBeAverage(color, [pixels[offset], pixels[offset + 1], pixels[offset + 2]]);
    }

    [Fact]
    public void LastPixelOfTheImage_CanBeSampled()
    {
        byte[] pixels = CreateImage(new Random(5));
        int offset = (Height - 1) * RowBytes + (Width - 1) * 4;

        Color color = LedColorSampler.Average(Wrap(pixels), new SKRectI(Width - 1, Height - 1, Width, Height));

        ShouldBeAverage(color, [pixels[offset], pixels[offset + 1], pixels[offset + 2]]);
    }

    [Fact]
    public void RectanglePartlyOutsideTheImage_OnlyAveragesThePixelsInside()
    {
        byte[] pixels = CreateImage(new Random(6));

        Color color = LedColorSampler.Average(Wrap(pixels), new SKRectI(Width - 3, -5, Width + 10, 4));

        ShouldBeAverage(color, ReferenceAverage(pixels, new SKRectI(Width - 3, 0, Width, 4)));
    }

    [Theory]
    [InlineData(10, 10, 10, 20)]
    [InlineData(10, 10, 20, 10)]
    [InlineData(-10, -10, 0, 0)]
    [InlineData(Width, 0, Width + 5, 5)]
    [InlineData(0, Height, 5, Height + 5)]
    public void EmptyRectangleOrRectangleOutsideTheImage_IsBlack(int left, int top, int right, int bottom)
    {
        byte[] pixels = CreateImage(new Random(7));

        LedColorSampler.Average(Wrap(pixels), new SKRectI(left, top, right, bottom)).ShouldBe(new Color(1f, 0f, 0f, 0f));
    }

    [Fact]
    public void Averages_AreNotRounded_RGBNetRoundsThemWhenWritingTheDevice()
    {
        byte[] pixels = new byte[RowBytes * Height];
        pixels.AsSpan(0, 4).Fill(1);
        pixels.AsSpan(4, 4).Fill(2);

        Color color = LedColorSampler.Average(Wrap(pixels), new SKRectI(0, 0, 2, 1));

        ShouldBeAverage(color, [1.5, 1.5, 1.5]);
        color.R8.ShouldBe((byte) 2);
    }

    [Fact]
    public void Colors_AreOpaque_WhateverThePixelsAlpha()
    {
        byte[] pixels = CreateImage(new Random(8));
        Color[] colors = new Color[20];
        LedColorSampler sampler = new(Enumerable.Range(0, colors.Length).Select(i => SKRectI.Create(i, i, 3, 2)).ToArray());

        sampler.SampleAll(Wrap(pixels), colors);

        colors.ShouldAllBe(c => c.A == 1f);
    }

    [Fact]
    public void SampleAll_WithTooFewColors_Throws()
    {
        LedColorSampler sampler = new([new SKRectI(0, 0, 1, 1), new SKRectI(1, 1, 2, 2)]);
        byte[] pixels = new byte[RowBytes * Height];

        Should.Throw<ArgumentException>(() => sampler.SampleAll(Wrap(pixels), new Color[1]));
    }

    private static RefImage<ColorBGRA> Wrap(byte[] pixels) => RefImage<ColorBGRA>.Wrap(pixels, Width, Height, RowBytes);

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

    /// <summary>
    ///     The exact average of the blue, green and red channels, in byte steps
    /// </summary>
    private static double[] ReferenceAverage(byte[] pixels, SKRectI rectangle)
    {
        SKRectI inside = SKRectI.Intersect(rectangle, new SKRectI(0, 0, Width, Height));
        // Intersect reports an overlap of zero width as not empty
        if (inside.Width <= 0 || inside.Height <= 0)
            return [0, 0, 0];

        double[] sums = new double[3];
        for (int y = inside.Top; y < inside.Bottom; y++)
        for (int x = inside.Left; x < inside.Right; x++)
        for (int channel = 0; channel < 3; channel++)
            sums[channel] += pixels[y * RowBytes + x * 4 + channel];

        int count = inside.Width * inside.Height;
        return sums.Select(s => s / count).ToArray();
    }

    private static void ShouldBeAverage(Color actual, double[] blueGreenRed, string? context = null)
    {
        actual.A.ShouldBe(1f, context);
        ((double) actual.B * 255).ShouldBe(blueGreenRed[0], Precision, context);
        ((double) actual.G * 255).ShouldBe(blueGreenRed[1], Precision, context);
        ((double) actual.R * 255).ShouldBe(blueGreenRed[2], Precision, context);
    }
}
