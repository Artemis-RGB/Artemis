using System.Collections.Immutable;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using RGB.NET.Layout;
using KeyboardLayoutType = Artemis.Core.KeyboardLayoutType;

namespace Artemis.Core.Tests.Models;

public class ArtemisLayoutVariantTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid().ToString());
    private readonly string _layoutPath;

    public ArtemisLayoutVariantTests()
    {
        Directory.CreateDirectory(_folder);

        // An ANSI layout with an ISO variant: a tall enter, no backslash and the key next to the enter instead
        DeviceLayout layout = new()
        {
            Name = "Variant keyboard",
            Type = RGBDeviceType.Keyboard,
            Width = 500,
            Height = 200,
            Leds =
            [
                new LedLayout {Id = "Keyboard_A", X = 0, Y = 0, Width = 10, Height = 10},
                new LedLayout {Id = "Keyboard_Enter", X = 50, Y = 10, Width = 20, Height = 10},
                new LedLayout {Id = "Keyboard_Backslash", X = 50, Y = 0, Width = 15, Height = 10}
            ],
            Variants = ImmutableDictionary<RGB.NET.Core.KeyboardLayoutType, LayoutVariant>.Empty.Add(RGB.NET.Core.KeyboardLayoutType.ISO, new LayoutVariant
            {
                Leds =
                [
                    new LedLayout {Id = "Keyboard_Enter", X = 55, Y = 0, Width = 15, Height = 20},
                    new LedLayout {Id = "Keyboard_NonUsTilde", X = 45, Y = 10, Width = 10, Height = 10}
                ],
                RemovedLeds = ["Keyboard_Backslash"]
            })
        };

        _layoutPath = Path.Combine(_folder, "Variant keyboard.json");
        DeviceLayoutSerializer.Save(layout, _layoutPath);
    }

    [Fact]
    public void AnIsoKeyboard_GetsTheIsoVariant()
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.PhysicalLayout = KeyboardLayoutType.ISO;

        ArtemisLayout layout = new(_layoutPath);
        keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBe(KeyboardLayoutType.ISO);
        ShouldHaveTheIsoVariant(keyboard);
    }

    [Fact]
    public void AnAnsiKeyboard_GetsTheLayoutWithoutVariant()
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.PhysicalLayout = KeyboardLayoutType.ANSI;

        ArtemisLayout layout = new(_layoutPath);
        keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBeNull();
        ShouldHaveTheBaseLayout(keyboard);
    }

    [Theory]
    [InlineData(KeyboardLayoutType.JIS)]
    [InlineData(KeyboardLayoutType.ABNT)]
    public void KeyboardsBasedOnIso_GetTheIsoVariant(KeyboardLayoutType physicalLayout)
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.PhysicalLayout = physicalLayout;

        ArtemisLayout layout = new(_layoutPath);
        keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBe(KeyboardLayoutType.ISO);
        ShouldHaveTheIsoVariant(keyboard);
    }

    [Theory]
    [InlineData(KeyboardLayoutType.Unknown)]
    [InlineData(KeyboardLayoutType.KS)]
    public void OtherKeyboards_GetTheLayoutWithoutVariant(KeyboardLayoutType physicalLayout)
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.PhysicalLayout = physicalLayout;

        ArtemisLayout layout = new(_layoutPath);
        keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBeNull();
        ShouldHaveTheBaseLayout(keyboard);
    }

    [Fact]
    public void ApplyingTheLayoutAgain_FollowsAChangedPhysicalLayout()
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.PhysicalLayout = KeyboardLayoutType.ISO;
        ArtemisLayout layout = new(_layoutPath);
        keyboard.ApplyLayout(layout, false, false);

        keyboard.PhysicalLayout = KeyboardLayoutType.ANSI;
        keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBeNull();
        ShouldHaveTheBaseLayout(keyboard);
    }

    [Fact]
    public void ALayoutThatIsNotApplied_HasTheLedsWithoutVariant()
    {
        ArtemisLayout layout = new(_layoutPath);

        layout.Variant.ShouldBeNull();
        layout.ResolvedLayout.ShouldBeSameAs(layout.RgbLayout);
        layout.Leds.Select(l => l.RgbLayout.Id).ShouldBe(["Keyboard_A", "Keyboard_Enter", "Keyboard_Backslash"]);
    }

    [Fact]
    public void AVariantWithAnImage_ShowsItsImage()
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        ArtemisLayout layout = new(SaveLayoutWithImages("Iso.png"));
        layout.Image.ShouldNotBeNull().LocalPath.ShouldBe(Path.Combine(_folder, "Ansi.png"));

        keyboard.PhysicalLayout = KeyboardLayoutType.ISO;
        keyboard.ApplyLayout(layout, false, false);
        layout.Image.ShouldNotBeNull().LocalPath.ShouldBe(Path.Combine(_folder, "Iso.png"));

        keyboard.PhysicalLayout = KeyboardLayoutType.ANSI;
        keyboard.ApplyLayout(layout, false, false);
        layout.Image.ShouldNotBeNull().LocalPath.ShouldBe(Path.Combine(_folder, "Ansi.png"));
    }

    [Fact]
    public void AVariantWithoutImages_ShowsTheImageOfTheLayout()
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.PhysicalLayout = KeyboardLayoutType.ISO;
        ArtemisLayout layout = new(SaveLayoutWithImages(null));

        keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBe(KeyboardLayoutType.ISO);
        layout.Image.ShouldNotBeNull().LocalPath.ShouldBe(Path.Combine(_folder, "Ansi.png"));
    }

    [Fact]
    public void ExportingALayout_KeepsItsVariants()
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.PhysicalLayout = KeyboardLayoutType.ISO;
        ArtemisLayout layout = new(_layoutPath);
        keyboard.ApplyLayout(layout, false, false);
        string exportPath = Path.Combine(_folder, "Export", "Variant keyboard.json");

        layout.Export(exportPath);

        ArtemisLayout exported = new(exportPath);
        exported.Leds.Select(l => l.RgbLayout.Id).ShouldBe(["Keyboard_A", "Keyboard_Enter", "Keyboard_Backslash"]);
        exported.RgbLayout.Variants.Keys.ShouldBe([RGB.NET.Core.KeyboardLayoutType.ISO]);
        keyboard.ApplyLayout(exported, false, false);
        ShouldHaveTheIsoVariant(keyboard);
    }

    // A layout with the image Ansi.png and an ISO variant with the provided image, or without images
    private string SaveLayoutWithImages(string? isoImage)
    {
        DeviceLayout layout = new()
        {
            Name = "Image keyboard",
            Type = RGBDeviceType.Keyboard,
            Width = 500,
            Height = 200,
            Image = "Ansi.png",
            Leds = [new LedLayout {Id = "Keyboard_A", X = 0, Y = 0, Width = 10, Height = 10}],
            Variants = ImmutableDictionary<RGB.NET.Core.KeyboardLayoutType, LayoutVariant>.Empty.Add(RGB.NET.Core.KeyboardLayoutType.ISO, new LayoutVariant
            {
                Image = isoImage,
                Leds = [new LedLayout {Id = "Keyboard_A", X = 0, Y = 0, Width = 20, Height = 10}]
            })
        };

        string path = Path.Combine(_folder, "Image keyboard.json");
        DeviceLayoutSerializer.Save(layout, path);
        return path;
    }

    private static void ShouldHaveTheIsoVariant(ArtemisDevice keyboard)
    {
        ArtemisLed enter = keyboard.Leds.Single(l => l.RgbLed.Id == LedId.Keyboard_Enter);
        enter.RgbLed.Size.ShouldBe(new Size(15, 20));
        enter.Layout.ShouldNotBeNull().RgbLayout.Height.ShouldBe(20);
        keyboard.Leds.Single(l => l.RgbLed.Id == LedId.Keyboard_NonUsTilde).Layout.ShouldNotBeNull();
        keyboard.Layout.ShouldNotBeNull().Leds.ShouldNotContain(l => l.RgbLayout.Id == "Keyboard_Backslash");
    }

    private static void ShouldHaveTheBaseLayout(ArtemisDevice keyboard)
    {
        ArtemisLed enter = keyboard.Leds.Single(l => l.RgbLed.Id == LedId.Keyboard_Enter);
        enter.RgbLed.Size.ShouldBe(new Size(20, 10));
        enter.Layout.ShouldNotBeNull().RgbLayout.Height.ShouldBe(10);
        keyboard.Leds.FirstOrDefault(l => l.RgbLed.Id == LedId.Keyboard_NonUsTilde)?.Layout.ShouldBeNull();
        keyboard.Layout.ShouldNotBeNull().Leds.ShouldContain(l => l.RgbLayout.Id == "Keyboard_Backslash");
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }
}
