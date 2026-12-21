using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using RGB.NET.Layout;
using SkiaSharp;

namespace Artemis.Core.Tests.Models;

/// <summary>
///     How applying a layout changes the LEDs of the RGB.NET device: on top of the LEDs as the device provider created them,
///     in one configuration, moving the LEDs the device already has instead of recreating them.
/// </summary>
public class ArtemisDeviceLayoutTests : RenderTestBase
{
    [Fact]
    public void ApplyingALayout_KeepsTheLedsTheDeviceAlreadyHas()
    {
        Led a = Led(LedId.Keyboard_A).RgbLed;
        Led enter = Led(LedId.Keyboard_Enter).RgbLed;

        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), true, true);

        Led(LedId.Keyboard_A).RgbLed.ShouldBeSameAs(a);
        Led(LedId.Keyboard_Enter).RgbLed.ShouldBeSameAs(enter);
    }

    [Fact]
    public void ApplyingALayout_TakesTheDeviceSizeAsItIs()
    {
        string path = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid() + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            DeviceLayoutSerializer.Save(new DeviceLayout
            {
                Type = RGBDeviceType.Keyboard,
                Vendor = "Artemis",
                Model = "Fractional keyboard",
                Width = 440.6f,
                Height = 150.4f,
                Leds = [new LedLayout {Id = "Keyboard_A", Width = 19, Height = 19}]
            }, path);

            Keyboard.ApplyLayout(new ArtemisLayout(path), false, false);

            Keyboard.RgbDevice.Size.ShouldBe(new Size(440.6f, 150.4f));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ApplyingTheSameLayoutAgain_DoesNotChangeTheLeds()
    {
        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), true, true);
        List<Led> leds = Keyboard.RgbDevice.Leds.ToList();
        List<LedsChangedEventArgs> changes = RecordLedChanges();

        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), true, true);

        changes.ShouldBeEmpty();
        Keyboard.RgbDevice.Leds.ToList().ShouldBe(leds);
    }

    [Fact]
    public void SwitchingLayouts_ChangesTheLedsInOneStep()
    {
        // The ISO layout added NonUsBackslash and NonUsTilde and removed Backslash, the ANSI layout puts that back
        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), true, true);
        List<LedsChangedEventArgs> changes = RecordLedChanges();

        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardAnsi), true, true);

        LedsChangedEventArgs change = changes.ShouldHaveSingleItem();
        change.Added.Select(l => l.Id).ShouldBe([LedId.Keyboard_Backslash]);
        change.Removed.Select(l => l.Id).ShouldBe([LedId.Keyboard_NonUsBackslash, LedId.Keyboard_NonUsTilde], ignoreOrder: true);
    }

    [Fact]
    public void LedsCreatedByALayout_AreRemovedWhenTheNextLayoutDoesNotCreateThem()
    {
        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), true, true);

        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), false, false);

        Keyboard.GetLed(LedId.Keyboard_NonUsBackslash, false).ShouldBeNull();
        Keyboard.GetLed(LedId.Keyboard_NonUsTilde, false).ShouldBeNull();
        Keyboard.GetLed(LedId.Keyboard_Backslash, false).ShouldNotBeNull();
    }

    [Fact]
    public void ClearingALayout_ResetsTheLayoutData()
    {
        // The images in the custom data of XML layouts are converted, other custom data stays the metadata of the device and LEDs
        string folder = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "Metadata keyboard.xml");
            File.WriteAllText(path, File.ReadAllText(TestLayouts.XmlKeyboardIso)
                .Replace("<DeviceImage>L.png</DeviceImage>", "<DeviceImage>L.png</DeviceImage><Lighting>Rainbow</Lighting>")
                .Replace("<LogicalLayouts>", "<Lighting>Rainbow</Lighting><LogicalLayouts>"));
            Keyboard.ApplyLayout(new ArtemisLayout(path), true, true);
            Keyboard.RgbDevice.LayoutMetadata.ShouldNotBeNull();
            Led(LedId.Keyboard_Escape).RgbLed.LayoutMetadata.ShouldNotBeNull();

            Keyboard.ApplyLayout(null, false, false);

            Keyboard.Layout.ShouldBeNull();
            Keyboard.RgbDevice.LayoutMetadata.ShouldBeNull();
            Keyboard.RgbDevice.Leds.ShouldAllBe(l => l.LayoutMetadata == null);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ImagesInTheCustomDataOfXmlLayouts_AreNotPartOfTheMetadata()
    {
        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.XmlKeyboardIso), true, true);

        Keyboard.RgbDevice.LayoutMetadata.ShouldBeNull();
        Keyboard.RgbDevice.Leds.ShouldAllBe(l => l.LayoutMetadata == null);
    }

    [Fact]
    public void ALayoutThatOnlyMovesLeds_IsSampledFromTheNextFrame()
    {
        // Without creating or removing LEDs, only the ISO Enter moves and RGB.NET reports no LED change
        SKRect ansiEnter = Led(LedId.Keyboard_Enter).AbsoluteRectangle;
        Harness.Render(canvas => Fill(canvas, ansiEnter, SKColors.Red)).Dispose();
        List<LedsChangedEventArgs> changes = RecordLedChanges();

        Keyboard.ApplyLayout(new ArtemisLayout(TestLayouts.KeyboardIso), false, false);
        SKRect isoEnter = Led(LedId.Keyboard_Enter).AbsoluteRectangle;
        using RenderFrame frame = Harness.Render(canvas => Fill(canvas, isoEnter, SKColors.Blue));
        SaveOutput(frame);

        changes.ShouldBeEmpty();
        isoEnter.ShouldNotBe(ansiEnter);
        frame.GetColor(Keyboard, LedId.Keyboard_Enter).ShouldBeColor(SKColors.Blue);
    }

    private List<LedsChangedEventArgs> RecordLedChanges()
    {
        List<LedsChangedEventArgs> changes = [];
        Keyboard.RgbDevice.LedsChanged += (_, args) => changes.Add(args);
        return changes;
    }

    private static void Fill(SKCanvas canvas, SKRect rect, SKColor color)
    {
        using SKPaint paint = new() {Color = color};
        canvas.DrawRect(rect, paint);
    }
}
