using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Tests.Rendering;

/// <summary>
///     Overlays show a color on LEDs on top of the rendered frame, see <see cref="Services.IRenderService.AddOverlay" />.
/// </summary>
public class RenderOverlayTests : RenderTestBase
{
    [Fact]
    public void Overlay_ReplacesTheRenderedColorOfItsLeds()
    {
        using IDisposable overlay = Harness.AddOverlay([Led(LedId.Keyboard_A)], SKColors.White);

        using RenderFrame frame = RenderRedAAndS();

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.White);
        frame.GetColor(Keyboard, LedId.Keyboard_S).ShouldBeColor(SKColors.Red);
    }

    [Fact]
    public void Overlay_IsNotDrawnOnTheCanvas()
    {
        using IDisposable overlay = Harness.AddOverlay([Led(LedId.Keyboard_A)], SKColors.White);

        using RenderFrame frame = RenderRedAAndS();

        SKPointI center = ToCanvas(Led(LedId.Keyboard_A).AbsoluteRectangle);
        frame.Canvas.GetPixel(center.X, center.Y).ShouldBeColor(SKColors.Red);
    }

    [Fact]
    public void DisposingTheOverlay_GivesTheLedsTheirRenderedColorBack()
    {
        IDisposable overlay = Harness.AddOverlay([Led(LedId.Keyboard_A)], SKColors.White);
        RenderRedAAndS().Dispose();

        overlay.Dispose();
        using RenderFrame frame = RenderRedAAndS();

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Red);
    }

    [Fact]
    public void NewestOverlay_IsOnTop_UntilItIsDisposed()
    {
        using IDisposable white = Harness.AddOverlay([Led(LedId.Keyboard_A)], SKColors.White);
        IDisposable yellow = Harness.AddOverlay([Led(LedId.Keyboard_A)], SKColors.Yellow);

        using (RenderFrame frame = RenderRedAAndS())
            frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.Yellow);

        yellow.Dispose();
        using (RenderFrame frame = RenderRedAAndS())
            frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.White);
    }

    [Fact]
    public void TranslucentOverlay_IsBlendedOverTheRenderedColor()
    {
        using IDisposable overlay = Harness.AddOverlay([Led(LedId.Keyboard_A)], SKColors.Blue.WithAlpha(128));

        using RenderFrame frame = RenderRedAAndS();

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(new SKColor(127, 0, 128));
    }

    [Fact]
    public void Overlay_OnlyCoversTheDeviceOfItsLeds()
    {
        ArtemisDevice second = Harness.AddDevice(TestLayouts.KeyboardAnsi, 500, 0);
        using IDisposable overlay = Harness.AddOverlay([Led(LedId.Keyboard_A)], SKColors.White);

        using RenderFrame frame = Harness.Render(_ => { });

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.White);
        frame.GetColor(second, LedId.Keyboard_A).ShouldBeColor(SKColors.Black);
    }

    [Fact]
    public void Overlay_KeepsCoveringItsLeds_WhenALayoutRecreatesTheArtemisLeds()
    {
        ArtemisLed led = Led(LedId.Keyboard_A);
        using IDisposable overlay = Harness.AddOverlay([led], SKColors.White);

        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardAnsi), false, false);
        using RenderFrame frame = Harness.Render(_ => { });

        Led(LedId.Keyboard_A).ShouldNotBeSameAs(led);
        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(SKColors.White);
    }

    private RenderFrame RenderRedAAndS()
    {
        RenderFrame frame = Harness.Render(canvas =>
        {
            using SKPaint paint = new() {Color = SKColors.Red};
            canvas.DrawRect(Led(LedId.Keyboard_A).AbsoluteRectangle, paint);
            canvas.DrawRect(Led(LedId.Keyboard_S).AbsoluteRectangle, paint);
        });
        SaveOutput(frame);
        return frame;
    }

    private static SKPointI ToCanvas(SKRect rectangle)
    {
        return new SKPointI((int) (rectangle.MidX * RenderHarness.DefaultRenderScale), (int) (rectangle.MidY * RenderHarness.DefaultRenderScale));
    }
}
