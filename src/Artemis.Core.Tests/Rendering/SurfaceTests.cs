using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Tests.Rendering;

/// <summary>
///     How SurfaceManager keeps the texture in sync with the devices on the surface, and how device placement and color
///     correction affect what each LED receives.
/// </summary>
public class SurfaceTests : RenderTestBase
{
    #region Placement

    [Fact]
    public void DevicePosition_MovesWhereItsLedsSample()
    {
        Keyboard.X = 200;
        Keyboard.Y = 100;
        SKRect a = Led(LedId.Keyboard_A).AbsoluteRectangle;

        using RenderFrame frame = Harness.Render(canvas => Fill(canvas, a, SKColors.Red));
        SaveOutput(frame);

        a.Left.ShouldBe(240);
        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        // The surface always starts at the origin, so the canvas grows with the offset
        frame.Canvas.Width.ShouldBe(321);
    }

    [Fact]
    public void SurfaceNotStartingAtTheOrigin_TextureReachesItsRightAndBottomEdges()
    {
        Keyboard.X = 200;
        Keyboard.Y = 300;
        ArtemisLed rightmost = Keyboard.Leds.MaxBy(l => l.AbsoluteRectangle.Right)!;
        ArtemisLed lowest = Keyboard.Leds.MaxBy(l => l.AbsoluteRectangle.Bottom)!;

        using RenderFrame frame = Harness.Render(canvas =>
        {
            Fill(canvas, rightmost.AbsoluteRectangle, SKColors.Red);
            Fill(canvas, lowest.AbsoluteRectangle, SKColors.Blue);
        });
        SaveOutput(frame);

        // The texture still starts at the origin, so it covers the offset plus the device
        frame.Canvas.Width.ShouldBeGreaterThanOrEqualTo((int) (rightmost.AbsoluteRectangle.Right * RenderHarness.DefaultRenderScale));
        frame.Canvas.Height.ShouldBeGreaterThanOrEqualTo((int) (lowest.AbsoluteRectangle.Bottom * RenderHarness.DefaultRenderScale));
        frame.LedColors[rightmost].ShouldBeColor(SKColors.Red);
        frame.LedColors[lowest].ShouldBeColor(SKColors.Blue);
    }

    [Fact]
    public void MovingADeviceBeyondTheSurface_ResizesTheTexture()
    {
        SKRect originalA = Led(LedId.Keyboard_A).AbsoluteRectangle;
        using (RenderFrame before = Harness.Render(canvas => Fill(canvas, originalA, SKColors.Red)))
            before.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);

        Keyboard.X = 100;
        using RenderFrame after = Harness.Render(canvas => Fill(canvas, originalA, SKColors.Red));
        SaveOutput(after);

        // A moved away from the red rectangle, if the texture still used the old LED positions A would remain red
        after.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Black);
        after.Canvas.Width.ShouldBe(271);
    }

    [Fact]
    public void MovingADeviceWithinTheSurface_KeepsTheTextureAndResamplesItsLeds()
    {
        // The second keyboard decides the surface size, moving the first one stays within it
        Harness.AddDevice(TestLayouts.KeyboardIso, 500, 0);
        SKRect originalA = Led(LedId.Keyboard_A).AbsoluteRectangle;
        using (RenderFrame before = Harness.Render(canvas => Fill(canvas, originalA, SKColors.Red)))
            before.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        SKTexture texture = Harness.LastTexture.ShouldNotBeNull();
        int width = texture.ImageInfo.Width;

        Keyboard.X = 100;
        SKRect movedA = Led(LedId.Keyboard_A).AbsoluteRectangle;
        using (RenderFrame atOldPosition = Harness.Render(canvas => Fill(canvas, originalA, SKColors.Red)))
            atOldPosition.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Black);
        using RenderFrame atNewPosition = Harness.Render(canvas => Fill(canvas, movedA, SKColors.Red));
        SaveOutput(atNewPosition);

        atNewPosition.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        Harness.LastTexture.ShouldBeSameAs(texture);
        texture.ImageInfo.Width.ShouldBe(width);
    }

    [Fact]
    public void AddingADevice_GrowsTheTextureAndSamplesBothDevices()
    {
        ArtemisDevice second = Harness.AddDevice(TestLayouts.KeyboardIso, 500, 0);

        using RenderFrame frame = Harness.Render(canvas =>
        {
            Fill(canvas, Led(LedId.Keyboard_A).AbsoluteRectangle, SKColors.Red);
            Fill(canvas, second.GetLed(LedId.Keyboard_A, false)!.AbsoluteRectangle, SKColors.Blue);
        });
        SaveOutput(frame);

        frame.Canvas.Width.ShouldBeGreaterThan(450);
        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        frame.GetColor(second, LedId.Keyboard_A).ShouldBeColor(SKColors.Blue);
    }

    [Fact]
    public void RemovedDevice_KeepsShowingItsLastColors()
    {
        ArtemisDevice second = Harness.AddDevice(TestLayouts.KeyboardIso, 500, 0);
        SKRect secondA = second.GetLed(LedId.Keyboard_A, false)!.AbsoluteRectangle;
        Harness.Render(canvas => Fill(canvas, secondA, SKColors.Blue)).Dispose();

        Harness.RemoveDevice(second);
        using RenderFrame frame = Harness.Render(_ => { });
        SaveOutput(frame);

        // Nothing sends the device new colors, like real hardware it keeps whatever it received last
        frame.LedColors.Keys.ShouldNotContain(second.Leds[0]);
        frame.Canvas.Width.ShouldBe(221);
    }

    [Fact]
    public void OverlappingDevices_BothSampleTheSameCanvasRegardlessOfZIndex()
    {
        ArtemisDevice overlapping = Harness.AddDevice(TestLayouts.KeyboardAnsi);
        overlapping.ZIndex = 10;
        Keyboard.ZIndex = 1;

        using RenderFrame frame = Harness.Render(canvas => Fill(canvas, Led(LedId.Keyboard_A).AbsoluteRectangle, SKColors.Red));
        SaveOutput(frame);

        // The Z-index only orders devices in the device list, rendering doesn't use it
        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        frame.GetColor(overlapping, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
    }

    [Fact]
    public void RotatingADevice_UpdatesItsLeds()
    {
        ArtemisLed a = Led(LedId.Keyboard_A);
        SKRect beforeRotation = a.AbsoluteRectangle;
        int updates = 0;
        Keyboard.DeviceUpdated += (_, _) => updates++;

        Keyboard.Rotation = 90;

        a.AbsoluteRectangle.ShouldNotBe(beforeRotation);
        a.AbsoluteRectangle.Left.ShouldBe(a.RgbLed.AbsoluteBoundary.Location.X, 1);
        a.AbsoluteRectangle.Top.ShouldBe(a.RgbLed.AbsoluteBoundary.Location.Y, 1);
        updates.ShouldBe(1);
    }

    [Fact]
    public void ScalingADevice_UpdatesItsLeds()
    {
        ArtemisLed a = Led(LedId.Keyboard_A);
        SKRect beforeScaling = a.AbsoluteRectangle;
        int updates = 0;
        Keyboard.DeviceUpdated += (_, _) => updates++;

        Keyboard.Scale = 2;

        // Rounded outwards to the render scale, so slightly wider than twice the size
        a.AbsoluteRectangle.Width.ShouldBeInRange(beforeScaling.Width * 2, beforeScaling.Width * 2 + 4);
        updates.ShouldBe(1);
    }

    [Fact]
    public void RotatedDevice_SamplesFromItsRotatedLedPositions()
    {
        Keyboard.Rotation = 90;
        SKRect rotatedA = Led(LedId.Keyboard_A).AbsoluteRectangle;

        using RenderFrame frame = Harness.Render(canvas => Fill(canvas, rotatedA, SKColors.Red));
        SaveOutput(frame);

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        frame.GetColor(Keyboard, LedId.Keyboard_S).ShouldBeColor(SKColors.Black);
    }

    [Fact]
    public void ScaledDevice_SamplesFromItsScaledLedPositions()
    {
        Keyboard.Scale = 2;
        SKRect scaledA = Led(LedId.Keyboard_A).AbsoluteRectangle;

        using RenderFrame frame = Harness.Render(canvas => Fill(canvas, scaledA, SKColors.Red));
        SaveOutput(frame);

        scaledA.Width.ShouldBeInRange(36, 40);
        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        frame.GetColor(Keyboard, LedId.Keyboard_S).ShouldBeColor(SKColors.Black);
    }

    [Fact]
    public void DeviceAtANegativePosition_LedsOutsideTheTextureAreOff()
    {
        ArtemisDevice outside = Harness.AddDevice(TestLayouts.KeyboardIso, -500, 0);

        using RenderFrame frame = Harness.Render(canvas => Fill(canvas, SKRect.Create(-1000, -1000, 3000, 3000), SKColors.Red));
        SaveOutput(frame);

        // The texture starts at the origin, sample rectangles are clamped to it so LEDs beyond it get no color and are off
        // (#906). Before that they made SKTexture throw, which broke the frame for every device
        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        outside.Leds.Where(l => l.AbsoluteRectangle.Right <= 0).ShouldAllBe(l => frame.LedColors[l] == SKColors.Black);
    }

    [Fact]
    public void SurfaceBeyondTheMaximumTextureSize_LedsOutsideTheTextureAreOff()
    {
        // At a render scale of 0.5 the 4096 pixel texture limit is reached at 8192 surface units
        ArtemisDevice outside = Harness.AddDevice(TestLayouts.KeyboardIso, 9000, 0);

        using RenderFrame frame = Harness.Render(canvas => Fill(canvas, SKRect.Create(0, 0, 20000, 1000), SKColors.Red));

        frame.Canvas.Width.ShouldBe(4096);
        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        outside.Leds.ShouldAllBe(l => frame.LedColors[l] == SKColors.Black);
    }

    [Fact]
    public void LastRenderDuration_IncludesDrawingTheCanvas()
    {
        using RenderFrame frame = Harness.Render(_ => Thread.Sleep(20));

        Harness.LastRenderDuration.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(20));
        Harness.LastRenderDuration.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }

    #endregion

    #region Layouts

    [Fact]
    public void ApplyingALayoutWithOtherLeds_SamplesItsLedsFromTheNextFrame()
    {
        // The keyboard comes from the ANSI layout, the ISO layout adds two LEDs, removes Backslash and gives Enter another
        // shape and position
        SKRect ansiEnter = Led(LedId.Keyboard_Enter).AbsoluteRectangle;
        Harness.Render(canvas => Fill(canvas, ansiEnter, SKColors.Red)).Dispose();

        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), true, true);
        SKRect isoEnter = Led(LedId.Keyboard_Enter).AbsoluteRectangle;
        SKRect nonUsBackslash = Led(LedId.Keyboard_NonUsBackslash).AbsoluteRectangle;
        using RenderFrame frame = Harness.Render(canvas =>
        {
            Fill(canvas, isoEnter, SKColors.Blue);
            Fill(canvas, nonUsBackslash, SKColors.Lime);
        });
        SaveOutput(frame);

        isoEnter.ShouldNotBe(ansiEnter);
        Keyboard.GetLed(LedId.Keyboard_Backslash, false).ShouldBeNull();
        frame.GetColor(Keyboard, LedId.Keyboard_Enter).ShouldBeColor(SKColors.Blue);
        frame.GetColor(Keyboard, LedId.Keyboard_NonUsBackslash).ShouldBeColor(SKColors.Lime);
    }

    [Fact]
    public void ClearingALayout_SamplesTheLedsOfTheDeviceProviderAgain()
    {
        SKRect ansiEnter = Led(LedId.Keyboard_Enter).AbsoluteRectangle;
        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), true, true);
        Harness.Render(_ => { }).Dispose();

        Keyboard.ApplyLayout(null, false, false);
        using RenderFrame frame = Harness.Render(canvas =>
        {
            Fill(canvas, ansiEnter, SKColors.Blue);
            Fill(canvas, Led(LedId.Keyboard_Backslash).AbsoluteRectangle, SKColors.Lime);
        });
        SaveOutput(frame);

        Keyboard.GetLed(LedId.Keyboard_NonUsBackslash, false).ShouldBeNull();
        Led(LedId.Keyboard_Enter).AbsoluteRectangle.ShouldBe(ansiEnter);
        frame.GetColor(Keyboard, LedId.Keyboard_Enter).ShouldBeColor(SKColors.Blue);
        frame.GetColor(Keyboard, LedId.Keyboard_Backslash).ShouldBeColor(SKColors.Lime);
    }

    #endregion

    #region Color correction

    [Theory]
    [InlineData(0.5f, 1f, 1f, 127, 255, 255)]
    [InlineData(1f, 0f, 1f, 255, 0, 255)]
    [InlineData(1f, 1f, 0.25f, 255, 255, 63)]
    public void ColorScales_AreAppliedToWhatTheDeviceReceives(float red, float green, float blue, byte expectedRed, byte expectedGreen, byte expectedBlue)
    {
        Keyboard.RedScale = red;
        Keyboard.GreenScale = green;
        Keyboard.BlueScale = blue;

        using RenderFrame frame = Harness.Render(canvas => Fill(canvas, Led(LedId.Keyboard_A).AbsoluteRectangle, SKColors.White));

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(new SKColor(expectedRed, expectedGreen, expectedBlue));
        // The canvas itself is not corrected
        SKRectI pixel = SKRectI.Round(Led(LedId.Keyboard_A).AbsoluteRectangle);
        frame.Canvas.GetPixel(pixel.MidX / 2, pixel.MidY / 2).ShouldBe(SKColors.White);
    }

    [Fact]
    public void ColorScalesAboveOne_AreClampedToFullBrightness()
    {
        Keyboard.RedScale = 2;

        using RenderFrame frame = Harness.Render(canvas =>
        {
            Fill(canvas, Led(LedId.Keyboard_A).AbsoluteRectangle, new SKColor(100, 0, 0));
            Fill(canvas, Led(LedId.Keyboard_S).AbsoluteRectangle, new SKColor(200, 0, 0));
        });

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(new SKColor(200, 0, 0));
        frame.GetColor(Keyboard, LedId.Keyboard_S).ShouldBeColor(new SKColor(255, 0, 0));
    }

    [Fact]
    public void ColorScales_OnlyAffectTheirOwnDevice()
    {
        ArtemisDevice second = Harness.AddDevice(TestLayouts.KeyboardIso, 500, 0);
        Keyboard.RedScale = 0;

        using RenderFrame frame = Harness.Render(canvas =>
        {
            Fill(canvas, Led(LedId.Keyboard_A).AbsoluteRectangle, SKColors.Red);
            Fill(canvas, second.GetLed(LedId.Keyboard_A, false)!.AbsoluteRectangle, SKColors.Red);
        });

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Black);
        frame.GetColor(second, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
    }

    #endregion

    private static void Fill(SKCanvas canvas, SKRect rect, SKColor color)
    {
        using SKPaint paint = new() {Color = color};
        canvas.DrawRect(rect, paint);
    }
}
