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
    [InlineData("DE", "DE", "Keys/A_DE.png")]
    // Converted like JSON layouts: unknown logical layouts get the image without a name
    [InlineData("FR", null, "Keys/A.png")]
    [InlineData(null, null, "Keys/A.png")]
    public void XmlLayout_ShowsTheImageOfTheLogicalLayoutOrTheDefaultImage(string? logicalLayout, string? expectedName, string expectedImage)
    {
        ArtemisLedLayout led = ApplyAndGetLed(_xmlPath, logicalLayout);

        led.LogicalName.ShouldBe(expectedName);
        led.Image.ShouldBe(ImageUri(expectedImage));
    }

    [Fact]
    public void XmlLayout_WithoutAnImageWithoutName_ShowsTheLogicalLayoutMostLedsHaveByDefault()
    {
        string path = WriteXmlLayout("Named keyboard.xml",
            """<LogicalLayout Name="US" Image="Keys/A_US.png" /><LogicalLayout Name="DE" Image="Keys/A_DE.png" />""",
            """<LogicalLayout Name="DE" Image="Keys/B_DE.png" />""");

        ArtemisLayout layout = new(path);

        layout.Leds.Select(l => l.Image).ShouldBe([ImageUri("Keys/A_DE.png"), ImageUri("Keys/B_DE.png")]);
        ApplyAndGetLed(path, "US").Image.ShouldBe(ImageUri("Keys/A_US.png"));
    }

    [Fact]
    public void XmlLayout_WithAnEmptyImage_ShowsNoImage()
    {
        string path = WriteXmlLayout("Empty image keyboard.xml", """<LogicalLayout Name="DE" Image="Keys/A_DE.png" /><LogicalLayout Image="" />""");

        ApplyAndGetLed(path, null).Image.ShouldBeNull();
        ApplyAndGetLed(path, "DE").Image.ShouldBe(ImageUri("Keys/A_DE.png"));
    }

    [Fact]
    public void LayoutsThatAreNotApplied_ShowTheirDefaultImage()
    {
        new ArtemisLayout(_jsonPath).Leds.Single().Image.ShouldBe(ImageUri("Keys/A.png"));
        new ArtemisLayout(_xmlPath).Leds.Single().Image.ShouldBe(ImageUri("Keys/A.png"));
    }

    [Fact]
    public void LedLogicalLayoutNames_AreThoseWithAnImageOtherThanTheDefaultImage()
    {
        new ArtemisLayout(_jsonPath).Leds.Single().GetLogicalLayoutNames().ShouldBe(["DE"]);
        new ArtemisLayout(_xmlPath).Leds.Single().GetLogicalLayoutNames().ShouldBe(["DE", "US"], ignoreOrder: true);
    }

    [Fact]
    public void LayoutLogicalLayoutNames_IncludeTheLogicalLayoutOfTheDefaultImagesOfXmlLayouts()
    {
        string path = WriteXmlLayout("Named keyboard.xml", """<LogicalLayout Name="DE" Image="Keys/A_DE.png" /><LogicalLayout Name="US" Image="Keys/A_US.png" />""");

        ArtemisLayout layout = new(path);

        layout.Leds.Single().GetLogicalLayoutNames().ShouldBe(["US"]);
        layout.LogicalLayoutNames.ShouldBe(["DE", "US"]);
        new ArtemisLayout(_jsonPath).LogicalLayoutNames.ShouldBe(["DE"]);
    }

    [Fact]
    public void ImagePaths_AreTheDeviceImageAndTheImagesOfEveryLed()
    {
        new ArtemisLayout(_jsonPath).GetImagePaths().ShouldBe(["Keyboard.png", "Keys/A.png", "Keys/A_DE.png"], ignoreOrder: true);
        new ArtemisLayout(_xmlPath).GetImagePaths().ShouldBe(["Keyboard.png", "Keys/A.png", "Keys/A_DE.png", "Keys/A_US.png"], ignoreOrder: true);
    }

    [Fact]
    public void AnInvalidLayout_TellsWhyItCouldNotBeLoaded()
    {
        string path = Path.Combine(_folder, "Broken keyboard.json");
        File.WriteAllText(path, "{ \"name\": ");

        ArtemisLayout layout = new(path);

        layout.IsValid.ShouldBeFalse();
        layout.LoadError.ShouldNotBeNull().ShouldContain("Broken keyboard.json");
        layout.GetImagePaths().ShouldBeEmpty();
        new ArtemisLayout(_jsonPath).LoadError.ShouldBeNull();
    }

    [Fact]
    public void DeviceImage_IsReadFromJsonAndXmlLayouts()
    {
        new ArtemisLayout(_jsonPath).Image.ShouldBe(ImageUri("Keyboard.png"));
        new ArtemisLayout(_xmlPath).Image.ShouldBe(ImageUri("Keyboard.png"));
    }

    [Fact]
    public void ExportingAnXmlLayout_CreatesAJsonLayoutWithItsImages()
    {
        WriteImages("Keyboard.png", "Keys/A.png", "Keys/A_DE.png", "Keys/A_US.png");
        string exportPath = Path.Combine(_folder, "Export", "Exported keyboard.json");

        new ArtemisLayout(_xmlPath).Export(exportPath);

        File.ReadAllText(exportPath).TrimStart().ShouldStartWith("{");
        ArtemisLayout exported = new(exportPath);
        exported.IsValid.ShouldBeTrue();
        exported.Image.ShouldBe(new Uri(Path.Combine(_folder, "Export", "Keyboard.png"), UriKind.Absolute));
        exported.GetImagePaths().ShouldBe(["Keyboard.png", "Keys/A.png", "Keys/A_DE.png", "Keys/A_US.png"], ignoreOrder: true);
        exported.LogicalLayoutNames.ShouldBe(["DE", "US"], ignoreOrder: true);
        foreach (string image in exported.GetImagePaths())
            File.ReadAllText(Path.Combine(_folder, "Export", image)).ShouldBe(image);
    }

    [Fact]
    public void ExportingALayout_LeavesOutImagesThatDoNotExist()
    {
        WriteImages("Keyboard.png", "Keys/A.png");
        string exportPath = Path.Combine(_folder, "Export", "Exported keyboard.json");

        new ArtemisLayout(_jsonPath).Export(exportPath);

        File.Exists(Path.Combine(_folder, "Export", "Keys/A.png")).ShouldBeTrue();
        File.Exists(Path.Combine(_folder, "Export", "Keys/A_DE.png")).ShouldBeFalse();
        new ArtemisLayout(exportPath).GetImagePaths().ShouldContain("Keys/A_DE.png");
    }

    [Fact]
    public void ExportingALayoutNextToItself_KeepsItsImages()
    {
        WriteImages("Keyboard.png", "Keys/A.png", "Keys/A_DE.png", "Keys/A_US.png");

        new ArtemisLayout(_xmlPath).Export(Path.Combine(_folder, "Image keyboard.json"));

        File.ReadAllText(Path.Combine(_folder, "Keys/A_US.png")).ShouldBe("Keys/A_US.png");
        new ArtemisLayout(Path.Combine(_folder, "Image keyboard.json")).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void ExportingAnInvalidLayout_Throws()
    {
        string path = Path.Combine(_folder, "Broken keyboard.json");
        File.WriteAllText(path, "{ \"name\": ");

        Should.Throw<ArtemisCoreException>(() => new ArtemisLayout(path).Export(Path.Combine(_folder, "Export.json")));
    }

    // Image files that contain their own path, to tell copies apart
    private void WriteImages(params string[] images)
    {
        foreach (string image in images)
        {
            string path = Path.Combine(_folder, image);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, image);
        }
    }

    private static ArtemisLedLayout ApplyAndGetLed(string layoutPath, string? logicalLayout)
    {
        using RenderHarness harness = new();
        ArtemisDevice keyboard = harness.AddDevice(TestLayouts.KeyboardIso);
        keyboard.LogicalLayout = logicalLayout;

        keyboard.ApplyLayout(new ArtemisLayout(layoutPath), false, false);

        return keyboard.Leds.Single(l => l.RgbLed.Id == LedId.Keyboard_A).Layout.ShouldNotBeNull();
    }

    // An XML layout with the device image and the LEDs Keyboard_A, Keyboard_B, ... with the given logical layouts
    private string WriteXmlLayout(string fileName, params string[] ledLogicalLayouts)
    {
        string leds = string.Concat(ledLogicalLayouts.Select((logicalLayouts, i) =>
            $"""<Led Id="Keyboard_{(char) ('A' + i)}"><X>{i * 10}</X><Y>0</Y><Width>10</Width><Height>10</Height><CustomData><LogicalLayouts>{logicalLayouts}</LogicalLayouts></CustomData></Led>"""));
        string path = Path.Combine(_folder, fileName);
        File.WriteAllText(path, $"""
                                 <?xml version="1.0" encoding="utf-8"?>
                                 <Device xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
                                   <Name>Image keyboard</Name>
                                   <Type>Keyboard</Type>
                                   <Width>500</Width>
                                   <Height>200</Height>
                                   <CustomData>
                                     <DeviceImage>Keyboard.png</DeviceImage>
                                   </CustomData>
                                   <Leds>{leds}</Leds>
                                 </Device>
                                 """);
        return path;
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
