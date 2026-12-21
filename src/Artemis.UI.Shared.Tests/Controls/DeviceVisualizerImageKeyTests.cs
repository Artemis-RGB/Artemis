using System.Collections.Immutable;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using RGB.NET.Layout;
using KeyboardLayoutType = Artemis.Core.KeyboardLayoutType;

namespace Artemis.UI.Shared.Tests.Controls;

/// <summary>
///     Devices share a cached device image only if it looks the same for both: same layout file, same variant of it and
///     same logical layout, which picks the images of the LEDs.
/// </summary>
public class DeviceVisualizerImageKeyTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Artemis.UI.Shared.Tests", Guid.NewGuid().ToString());
    private readonly string _layoutPath;
    private readonly RenderHarness _harness = new();

    public DeviceVisualizerImageKeyTests()
    {
        Directory.CreateDirectory(_folder);

        // An ANSI layout with an ISO variant and an image per logical layout for the A key
        _layoutPath = Path.Combine(_folder, "Variant keyboard.json");
        DeviceLayoutSerializer.Save(new DeviceLayout
        {
            Type = RGBDeviceType.Keyboard,
            Width = 100,
            Height = 20,
            Leds =
            [
                new LedLayout
                {
                    Id = "Keyboard_A", Width = 10, Height = 10, Image = "A.png",
                    Images = ImmutableDictionary<string, string>.Empty.Add("DE", "A_DE.png").Add("FR", "Q_FR.png")
                },
                new LedLayout {Id = "Keyboard_Enter", X = 50, Y = 10, Width = 20, Height = 10}
            ],
            Variants = ImmutableDictionary<RGB.NET.Core.KeyboardLayoutType, LayoutVariant>.Empty.Add(RGB.NET.Core.KeyboardLayoutType.ISO, new LayoutVariant
            {
                Leds = [new LedLayout {Id = "Keyboard_Enter", X = 55, Y = 0, Width = 15, Height = 20}]
            })
        }, _layoutPath);
    }

    [Fact]
    public void KeyboardsWithTheSameVariantAndLogicalLayout_ShareTheirImage()
    {
        ArtemisDevice first = AddKeyboard(KeyboardLayoutType.ISO, "DE");
        ArtemisDevice second = AddKeyboard(KeyboardLayoutType.ISO, "DE");

        GetKey(second).ShouldBe(GetKey(first));
    }

    [Fact]
    public void KeyboardsWithAnotherVariant_GetAnImageOfTheirOwn()
    {
        ArtemisDevice ansi = AddKeyboard(KeyboardLayoutType.ANSI, "DE");
        ArtemisDevice iso = AddKeyboard(KeyboardLayoutType.ISO, "DE");

        GetKey(iso).ShouldNotBe(GetKey(ansi));
    }

    [Fact]
    public void KeyboardsWithAnotherLogicalLayout_GetAnImageOfTheirOwn()
    {
        ArtemisDevice german = AddKeyboard(KeyboardLayoutType.ISO, "DE");
        ArtemisDevice french = AddKeyboard(KeyboardLayoutType.ISO, "FR");

        GetKey(french).ShouldNotBe(GetKey(german));
    }

    public void Dispose()
    {
        _harness.Dispose();
        Directory.Delete(_folder, true);
    }

    private ArtemisDevice AddKeyboard(KeyboardLayoutType physicalLayout, string logicalLayout)
    {
        ArtemisDevice keyboard = _harness.AddDevice(TestLayouts.KeyboardAnsi);
        keyboard.PhysicalLayout = physicalLayout;
        keyboard.LogicalLayout = logicalLayout;
        keyboard.ApplyLayout(new ArtemisLayout(_layoutPath), false, false);
        return keyboard;
    }

    private static DeviceVisualizer.DeviceImageKey GetKey(ArtemisDevice device)
    {
        return DeviceVisualizer.GetDeviceImageKey(device, device.Layout.ShouldNotBeNull());
    }
}
