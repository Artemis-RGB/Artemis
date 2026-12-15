using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Tests.Rendering;

/// <summary>
///     The colors kept for previews: <see cref="ArtemisLed.RenderedColor" /> and <see cref="ArtemisDevice.RenderedFrames" />.
/// </summary>
public class RenderedColorTests : RenderTestBase
{
    [Fact]
    public void RenderedColor_IsTheColorTheLedGot()
    {
        using RenderFrame frame = RenderRedA();

        Led(LedId.Keyboard_A).RenderedColor.ShouldBeColor(SKColors.Red);
        Led(LedId.Keyboard_S).RenderedColor.ShouldBeColor(SKColors.Black);
    }

    [Fact]
    public void RenderedColor_IsBeforeTheDevicesCalibration()
    {
        Keyboard.RedScale = 0.5f;

        using RenderFrame frame = RenderRedA();

        frame.GetColor(Keyboard, LedId.Keyboard_A).ShouldBeColor(new SKColor(128, 0, 0));
        Led(LedId.Keyboard_A).RenderedColor.ShouldBeColor(SKColors.Red);
    }

    [Fact]
    public void RenderedColor_IncludesOverlays()
    {
        using IDisposable overlay = Harness.AddOverlay([Led(LedId.Keyboard_A)], SKColors.White);

        using RenderFrame frame = RenderRedA();

        Led(LedId.Keyboard_A).RenderedColor.ShouldBeColor(SKColors.White);
    }

    [Fact]
    public void RenderedColor_FollowsEveryFrame()
    {
        RenderRedA().Dispose();

        using RenderFrame frame = Harness.Render(_ => { });

        Led(LedId.Keyboard_A).RenderedColor.ShouldBeColor(SKColors.Black);
    }

    [Fact]
    public void LedsRecreatedByALayout_GetTheirRenderedColor()
    {
        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardAnsi), false, false);

        using RenderFrame frame = RenderRedA();

        Led(LedId.Keyboard_A).RenderedColor.ShouldBeColor(SKColors.Red);
    }

    [Fact]
    public void RenderedFrames_CountsTheFramesOfEachAttachedDevice()
    {
        ArtemisDevice second = Harness.AddDevice(TestLayouts.KeyboardAnsi, 500, 0);
        Harness.Render(_ => { }).Dispose();
        long keyboardFrames = Keyboard.RenderedFrames;
        long secondFrames = second.RenderedFrames;

        Harness.Render(_ => { }).Dispose();
        Harness.RemoveDevice(second);
        Harness.Render(_ => { }).Dispose();

        Keyboard.RenderedFrames.ShouldBe(keyboardFrames + 2);
        second.RenderedFrames.ShouldBe(secondFrames + 1);
    }

    private RenderFrame RenderRedA()
    {
        RenderFrame frame = Harness.Render(canvas =>
        {
            using SKPaint paint = new() {Color = SKColors.Red};
            canvas.DrawRect(Led(LedId.Keyboard_A).AbsoluteRectangle, paint);
        });
        SaveOutput(frame);
        return frame;
    }
}
