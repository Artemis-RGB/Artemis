using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Models;

/// <summary>
///     Which layout file a device provider loads for a device: JSON before XML, the file per physical layout of keyboards
///     after the JSON layout with variants, and JSON layouts that list the USB ID or the model of the device.
/// </summary>
public class LayoutFileFinderTests : IDisposable
{
    private const string Model = "Test keyboard";
    private static readonly UsbId UsbId = new(0x046D, 0xC33C);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid().ToString());

    public LayoutFileFinderTests()
    {
        Directory.CreateDirectory(_folder);
    }

    [Theory]
    [InlineData(new[] {"Test keyboard.json", "Test keyboard-ISO.json", "Test keyboard-ISO.xml", "Test keyboard.xml"}, "Test keyboard.json")]
    [InlineData(new[] {"Test keyboard-ISO.json", "Test keyboard-ISO.xml", "Test keyboard.xml"}, "Test keyboard-ISO.json")]
    [InlineData(new[] {"Test keyboard-ISO.xml", "Test keyboard.xml"}, "Test keyboard-ISO.xml")]
    [InlineData(new[] {"Test keyboard-ANSI.xml", "Test keyboard.xml"}, "Test keyboard.xml")]
    public void Find_TriesTheFilesOfAKeyboardInOrder(string[] files, string expected)
    {
        foreach (string file in files)
            WriteLayout(file);

        Find("ISO").ShouldBe(Path.Combine(_folder, expected));
    }

    [Fact]
    public void Find_PrefersJsonOverXml()
    {
        WriteLayout("Test keyboard.xml");
        WriteLayout("Test keyboard.json");

        Find().ShouldBe(Path.Combine(_folder, "Test keyboard.json"));
    }

    [Fact]
    public void Find_IgnoresFilesPerPhysicalLayoutForOtherDevices()
    {
        WriteLayout("Test keyboard-ISO.xml");

        Find().ShouldBeNull();
    }

    [Fact]
    public void Find_IgnoresAnExtensionInTheName()
    {
        WriteLayout("Test keyboard.json");

        LayoutFileFinder.Find(_folder, "Test keyboard.xml", null, Model, null).ShouldBe(Path.Combine(_folder, "Test keyboard.json"));
    }

    [Fact]
    public void Find_PrefersALayoutListingTheUsbId()
    {
        WriteLayout("Test keyboard.json");
        WriteLayout("Other keyboard.json", usbIds: [UsbId]);

        Find(usbId: UsbId).ShouldBe(Path.Combine(_folder, "Other keyboard.json"));
        Find(usbId: new UsbId(0x046D, 0xC33D)).ShouldBe(Path.Combine(_folder, "Test keyboard.json"));
    }

    [Fact]
    public void Find_FallsBackToALayoutListingTheModel()
    {
        WriteLayout("Other keyboard.json", "Other keyboard", ["TEST KEYBOARD"]);

        Find().ShouldBe(Path.Combine(_folder, "Other keyboard.json"));

        // A file named after the model still comes first
        WriteLayout("Test keyboard.xml");
        Find().ShouldBe(Path.Combine(_folder, "Test keyboard.xml"));
    }

    [Fact]
    public void Find_LeavesOutFilesOfOtherPhysicalLayoutsWhenSearchingKeyboards()
    {
        WriteLayout("Other keyboard-ISO.json", Model, usbIds: [UsbId]);

        Find("ANSI", UsbId).ShouldBeNull();
        Find("UNKNOWN", UsbId).ShouldBeNull();
        Find("ISO", UsbId).ShouldBe(Path.Combine(_folder, "Other keyboard-ISO.json"));
        Find("ISO").ShouldBe(Path.Combine(_folder, "Other keyboard-ISO.json"));

        // Other devices don't have a physical layout, and names that only look like one count as names
        Find(usbId: UsbId).ShouldBe(Path.Combine(_folder, "Other keyboard-ISO.json"));
        WriteLayout("Other keyboard-2.json", Model);
        Find("ANSI").ShouldBe(Path.Combine(_folder, "Other keyboard-2.json"));
    }

    [Fact]
    public void Find_TakesTheFirstFittingLayoutByFileName()
    {
        WriteLayout("B.json", Model);
        WriteLayout("A.json", Model);

        Find().ShouldBe(Path.Combine(_folder, "A.json"));
    }

    [Fact]
    public void Find_SkipsJsonFilesThatCannotBeLoaded()
    {
        File.WriteAllText(Path.Combine(_folder, "A.json"), "{ not a layout");
        WriteLayout("B.json", Model);

        Find().ShouldBe(Path.Combine(_folder, "B.json"));
    }

    [Fact]
    public void Find_ReadsLayoutsAgainAfterTheyChanged()
    {
        string path = WriteLayout("Other keyboard.json");
        File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Find(usbId: UsbId).ShouldBeNull();

        WriteLayout("Other keyboard.json", usbIds: [UsbId]);
        File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        Find(usbId: UsbId).ShouldBe(path);
    }

    [Fact]
    public void Find_InAFolderThatDoesNotExist_FindsNothing()
    {
        LayoutFileFinder.Find(Path.Combine(_folder, "Missing"), Model, null, Model, UsbId).ShouldBeNull();
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    private string? Find(string? physicalLayout = null, UsbId? usbId = null)
    {
        return LayoutFileFinder.Find(_folder, Model, physicalLayout, Model, usbId);
    }

    private string WriteLayout(string fileName, string? model = null, string[]? models = null, UsbId[]? usbIds = null)
    {
        // The finder only looks into JSON layouts, the content of files named .xml doesn't matter
        string path = Path.Combine(_folder, fileName);
        DeviceLayoutSerializer.Save(new DeviceLayout
        {
            Type = RGBDeviceType.Keyboard,
            Model = model,
            Models = [..models ?? []],
            UsbIds = [..usbIds ?? []],
            Width = 10,
            Height = 10,
            Leds = [new LedLayout {Id = "Keyboard_A", Width = 10, Height = 10}]
        }, path);
        return path;
    }
}
