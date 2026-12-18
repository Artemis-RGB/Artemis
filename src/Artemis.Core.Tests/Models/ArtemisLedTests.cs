using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;

namespace Artemis.Core.Tests.Models;

public class ArtemisLedTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid().ToString());

    public ArtemisLedTests()
    {
        Directory.CreateDirectory(_folder);
    }

    [Fact]
    public void LedLayout_IsFoundWhenTheLayoutSpellsTheIdInDifferentCase()
    {
        // RGB.NET reads LED ids ignoring case, so layouts in the wild use ids like "Ledstripe1" for LedStripe1
        string layoutPath = Path.Combine(_folder, "Lowercase LED strip.xml");
        File.WriteAllText(layoutPath, File.ReadAllText(TestLayouts.SmallLedStrip).Replace("\"LedStripe", "\"ledstripe"));
        using RenderHarness harness = new();
        ArtemisDevice device = harness.AddDevice(TestLayouts.SmallLedStrip);

        ArtemisLayout layout = new(layoutPath);
        layout.IsValid.ShouldBeTrue();
        device.ApplyLayout(layout, false, false);

        device.Leds.Count.ShouldBe(20);
        foreach (ArtemisLed led in device.Leds)
        {
            led.Layout.ShouldNotBeNull();
            led.Layout.RgbLayout.Id.ShouldBe(led.RgbLed.Id.ToString(), StringCompareShould.IgnoreCase);
        }
    }

    [Fact]
    public void LedLayout_IsFoundWhenTheLayoutHasSpacesAroundTheId()
    {
        // RGB.NET trims LED ids when applying a layout, the LED has to find its layout the same way
        string layoutPath = Path.Combine(_folder, "Spaced LED strip.xml");
        File.WriteAllText(layoutPath, File.ReadAllText(TestLayouts.SmallLedStrip).Replace("\"LedStripe", "\" LedStripe"));
        using RenderHarness harness = new();
        ArtemisDevice device = harness.AddDevice(TestLayouts.SmallLedStrip);

        ArtemisLayout layout = new(layoutPath);
        layout.IsValid.ShouldBeTrue();
        device.ApplyLayout(layout, false, false);

        device.Leds.Count.ShouldBe(20);
        foreach (ArtemisLed led in device.Leds)
            led.Layout.ShouldNotBeNull().RgbLayout.LedId.ShouldBe(led.RgbLed.Id);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }
}
