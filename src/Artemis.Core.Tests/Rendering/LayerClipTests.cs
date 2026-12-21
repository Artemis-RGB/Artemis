using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.LayerBrushes;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Tests.Rendering;

/// <summary>
///     Layers clip to their LEDs with a region in canvas pixels that is kept between frames, it has to follow the LEDs and
///     the transformation of the canvas
/// </summary>
public class LayerClipTests : RenderTestBase
{
    [Fact]
    public void MovedDevice_LayerClipsToWhereItsLedsAreNow()
    {
        Profile profile = Harness.CreateProfile();
        Harness.AddLayer<SolidColorTestBrush>(profile.GetRootFolder(), [Led(LedId.Keyboard_A)]);
        // Layers populate their LEDs from what was last saved, like profiles loaded from storage
        Harness.Save(profile);
        SKRect before = Led(LedId.Keyboard_A).AbsoluteRectangle;
        Render(profile).Dispose();

        Keyboard.X = 100;
        // ProfileService repopulates the LEDs of the layers when a device changes
        profile.PopulateLeds(Harness.Devices);
        using RenderFrame frame = Render(profile);

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
        frame.Canvas.GetPixel(CanvasPixel(before.MidX), CanvasPixel(before.MidY)).ShouldBe(SKColors.Black);
    }

    [Fact]
    public void RotatedCanvas_LayerClipsToItsRotatedLeds()
    {
        Profile profile = Harness.CreateProfile();
        Harness.AddLayer<SolidColorTestBrush>(profile.GetRootFolder(), [Led(LedId.Keyboard_Space)]);
        SKRect space = Led(LedId.Keyboard_Space).AbsoluteRectangle;
        Render(profile).Dispose();

        // Turned a quarter of the way up around its center, the wide space bar crosses the keys above it
        using RenderFrame frame = Harness.Render(canvas =>
        {
            profile.Update(0.1);
            canvas.RotateDegrees(-45, space.MidX, space.MidY);
            profile.Render(canvas, SKPointI.Empty, null);
        });
        SaveOutput(frame);

        float distance = space.Width * 0.4f;
        float diagonal = distance / MathF.Sqrt(2);
        frame.Canvas.GetPixel(CanvasPixel(space.MidX), CanvasPixel(space.MidY)).ShouldBe(SKColors.Red);
        frame.Canvas.GetPixel(CanvasPixel(space.MidX + diagonal), CanvasPixel(space.MidY - diagonal)).ShouldBe(SKColors.Red);
        frame.Canvas.GetPixel(CanvasPixel(space.MidX + distance), CanvasPixel(space.MidY)).ShouldBe(SKColors.Black);
    }

    private static int CanvasPixel(float surfacePosition)
    {
        return (int) (surfacePosition * RenderHarness.DefaultRenderScale);
    }
}
