using Artemis.Core.Providers;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Plugins;

/// <summary>
///     The layout a device provider loads from its plugin folder, <see cref="Models.LayoutFileFinderTests" /> covers the
///     order the files are tried in.
/// </summary>
public class DeviceProviderLayoutTests : IDisposable
{
    private const string Model = "Test keyboard";

    // A manufacturer of its own keeps the layouts of these tests apart from anything else in the test plugin's folder
    private readonly string _manufacturer = $"Layout test {Guid.NewGuid()}";
    private readonly string _deviceLayout = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid() + ".json");
    private readonly RenderHarness _harness = new();
    private readonly string _userLayouts = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid().ToString());
    private readonly string _folder;
    private readonly string _userFolder;
    private readonly ArtemisDevice _device;

    public DeviceProviderLayoutTests()
    {
        _folder = Path.Combine(AppContext.BaseDirectory, "Layouts", _manufacturer, "Keyboard");
        Directory.CreateDirectory(_folder);
        Directory.CreateDirectory(Path.GetDirectoryName(_deviceLayout)!);
        DeviceLayoutSerializer.Save(new DeviceLayout
        {
            Type = RGBDeviceType.Keyboard,
            Vendor = _manufacturer,
            Model = Model,
            Width = 10,
            Height = 10,
            Leds = [new LedLayout {Id = "Keyboard_A", Width = 10, Height = 10}]
        }, _deviceLayout);

        _device = _harness.AddDevice(_deviceLayout);
        _device.PhysicalLayout = KeyboardLayoutType.ISO;
        _device.DeviceProvider.UserLayoutsFolder = _userLayouts;
        _userFolder = Path.Combine(_userLayouts, _manufacturer, "Keyboard");
        Directory.CreateDirectory(_userFolder);
    }

    [Fact]
    public void LoadLayout_PrefersTheJsonLayoutWithVariantsOverTheXmlFileOfThePhysicalLayout()
    {
        File.Copy(TestLayouts.XmlKeyboardIso, Path.Combine(_folder, "Test keyboard-ISO.xml"));
        File.Copy(_deviceLayout, Path.Combine(_folder, "Test keyboard.json"));

        ArtemisLayout layout = _device.DeviceProvider.LoadLayout(_device);

        layout.FilePath.ShouldBe(Path.Combine(_folder, "Test keyboard.json"));
        layout.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void LoadLayout_FindsTheXmlFileOfThePhysicalLayout()
    {
        File.Copy(TestLayouts.XmlKeyboardIso, Path.Combine(_folder, "Test keyboard-ANSI.xml"));
        File.Copy(TestLayouts.XmlKeyboardIso, Path.Combine(_folder, "Test keyboard-ISO.xml"));

        ArtemisLayout layout = _device.DeviceProvider.LoadLayout(_device);

        layout.FilePath.ShouldBe(Path.Combine(_folder, "Test keyboard-ISO.xml"));
        layout.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void LoadLayout_UsesTheLayoutNameOfThePlugin_WithOrWithoutAnExtension()
    {
        File.Copy(TestLayouts.XmlKeyboardIso, Path.Combine(_folder, "Special keyboard-ISO.xml"));
        TestDeviceProvider provider = (TestDeviceProvider) _device.DeviceProvider;

        provider.LayoutName = _ => "Special keyboard-ISO";
        provider.LoadLayout(_device).FilePath.ShouldBe(Path.Combine(_folder, "Special keyboard-ISO.xml"));

        // Plugins built before layouts could be JSON return the name with an extension
        provider.LayoutName = _ => "Special keyboard-ISO.xml";
        provider.LoadLayout(_device).FilePath.ShouldBe(Path.Combine(_folder, "Special keyboard-ISO.xml"));
    }

    [Fact]
    public void LoadLayout_WithoutALayoutFile_IsInvalidAndPointsAtTheJsonFile()
    {
        ArtemisLayout layout = _device.DeviceProvider.LoadLayout(_device);

        layout.IsValid.ShouldBeFalse();
        layout.FilePath.ShouldBe(Path.Combine(_folder, "Test keyboard.json"));
    }

    [Fact]
    public void LoadUserLayout_FindsTheLayoutInTheUserLayoutsFolder()
    {
        File.Copy(_deviceLayout, Path.Combine(_userFolder, "Test keyboard.json"));

        ArtemisLayout layout = _device.DeviceProvider.LoadUserLayout(_device);

        layout.IsValid.ShouldBeTrue();
        layout.FilePath.ShouldBe(Path.Combine(_userFolder, "Test keyboard.json"));
    }

    [Fact]
    public void DefaultLayout_PrefersTheUserLayoutOverTheLayoutOfThePlugin()
    {
        File.Copy(_deviceLayout, Path.Combine(_folder, "Test keyboard.json"));
        File.Copy(TestLayouts.XmlKeyboardIso, Path.Combine(_userFolder, "Test keyboard-ISO.xml"));

        new DefaultLayoutProvider().GetDeviceLayout(_device)!.FilePath.ShouldBe(Path.Combine(_userFolder, "Test keyboard-ISO.xml"));
    }

    [Fact]
    public void DefaultLayout_WithoutAUserLayout_IsTheLayoutOfThePlugin()
    {
        File.Copy(_deviceLayout, Path.Combine(_folder, "Test keyboard.json"));

        new DefaultLayoutProvider().GetDeviceLayout(_device)!.FilePath.ShouldBe(Path.Combine(_folder, "Test keyboard.json"));
    }

    public void Dispose()
    {
        _harness.Dispose();
        Directory.Delete(Path.Combine(AppContext.BaseDirectory, "Layouts", _manufacturer), true);
        Directory.Delete(_userLayouts, true);
        File.Delete(_deviceLayout);
    }
}
