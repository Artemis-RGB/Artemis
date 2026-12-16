using System.Collections.Immutable;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Models;

public class ArtemisLayoutImageTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid().ToString());
    private readonly string _jsonPath;
    private readonly string _xmlPath;

    public ArtemisLayoutImageTests()
    {
        Directory.CreateDirectory(_folder);

        _jsonPath = Path.Combine(_folder, "Image keyboard.json");
        DeviceLayoutSerializer.Save(new DeviceLayout
        {
            Name = "Image keyboard",
            Type = RGBDeviceType.Keyboard,
            Width = 500,
            Height = 200,
            Image = "Keyboard.png",
            Leds =
            [
                new LedLayout
                {
                    Id = "Keyboard_A", X = 0, Y = 0, Width = 10, Height = 10, Image = "Keys/A.png",
                    Images = new Dictionary<string, string> {["DE"] = "Keys/A_DE.png"}.ToImmutableDictionary()
                }
            ]
        }, _jsonPath);

        _xmlPath = Path.Combine(_folder, "Image keyboard.xml");
        File.WriteAllText(_xmlPath, """
                                    <?xml version="1.0" encoding="utf-8"?>
                                    <Device xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
                                      <Name>Image keyboard</Name>
                                      <Type>Keyboard</Type>
                                      <Width>500</Width>
                                      <Height>200</Height>
                                      <CustomData>
                                        <DeviceImage>Keyboard.png</DeviceImage>
                                      </CustomData>
                                      <Leds>
                                        <Led Id="Keyboard_A">
                                          <X>0</X>
                                          <Y>0</Y>
                                          <Width>10</Width>
                                          <Height>10</Height>
                                          <CustomData>
                                            <LogicalLayouts>
                                              <LogicalLayout Name="DE" Image="Keys/A_DE.png" />
                                              <LogicalLayout Name="US" Image="Keys/A_US.png" />
                                              <LogicalLayout Image="Keys/A.png" />
                                            </LogicalLayouts>
                                          </CustomData>
                                        </Led>
                                      </Leds>
                                    </Device>
                                    """);
    }

    [Theory]
    [InlineData("DE", "DE", "Keys/A_DE.png")]
    [InlineData("FR", null, "Keys/A.png")]
    [InlineData(null, null, "Keys/A.png")]
    public void JsonLayout_ShowsTheImageOfTheLogicalLayoutOrTheDefaultImage(string? logicalLayout, string? expectedName, string expectedImage)
    {
        ArtemisLedLayout led = ApplyAndGetLed(_jsonPath, logicalLayout);

        led.LogicalName.ShouldBe(expectedName);
        led.Image.ShouldBe(ImageUri(expectedImage));
    }

    [Theory]
    [InlineData("US", "US", "Keys/A_US.png")]
    // Unknown logical layouts get the first one with a name, as before
    [InlineData("FR", "DE", "Keys/A_DE.png")]
    [InlineData(null, null, "Keys/A.png")]
    public void XmlLayout_ShowsTheSameImagesAsBefore(string? logicalLayout, string? expectedName, string expectedImage)
    {
        ArtemisLedLayout led = ApplyAndGetLed(_xmlPath, logicalLayout);

        led.LogicalName.ShouldBe(expectedName);
        led.Image.ShouldBe(ImageUri(expectedImage));
    }

    [Fact]
    public void LayoutsThatAreNotApplied_ShowTheirFirstOrDefaultImage()
    {
        new ArtemisLayout(_jsonPath).Leds.Single().Image.ShouldBe(ImageUri("Keys/A.png"));
        new ArtemisLayout(_xmlPath).Leds.Single().Image.ShouldBe(ImageUri("Keys/A_DE.png"));
    }

    [Fact]
    public void LogicalLayoutNames_AreThoseWithAnImage()
    {
        new ArtemisLayout(_jsonPath).Leds.Single().GetLogicalLayoutNames().ShouldBe(["DE"]);
        new ArtemisLayout(_xmlPath).Leds.Single().GetLogicalLayoutNames().ShouldBe(["DE", "US"]);
    }

    [Fact]
    public void DeviceImage_IsReadFromJsonAndXmlLayouts()
    {
        new ArtemisLayout(_jsonPath).Image.ShouldBe(ImageUri("Keyboard.png"));
        new ArtemisLayout(_xmlPath).Image.ShouldBe(ImageUri("Keyboard.png"));
    }

    private static ArtemisLedLayout ApplyAndGetLed(string layoutPath, string? logicalLayout)
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.LogicalLayout = logicalLayout;

        keyboard.ApplyLayout(new ArtemisLayout(layoutPath), false, false);

        return keyboard.Leds.Single(l => l.RgbLed.Id == LedId.Keyboard_A).Layout.ShouldNotBeNull();
    }

    private Uri ImageUri(string image)
    {
        return new Uri(Path.Combine(_folder, image), UriKind.Absolute);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }
}
