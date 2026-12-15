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

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }
}
