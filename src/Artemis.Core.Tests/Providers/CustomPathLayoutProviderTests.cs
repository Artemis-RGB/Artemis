using Artemis.Core.Providers;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Providers;

/// <summary>
///     A layout file the user picked for a device, as the custom layout picker on the device's layout tab stores it.
/// </summary>
public class CustomPathLayoutProviderTests : RenderTestBase
{
    [Theory]
    [InlineData(".json")]
    [InlineData(".xml")]
    public void APickedLayoutFile_IsAppliedToTheDevice(string extension)
    {
        string path = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", Guid.NewGuid() + extension);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (extension == ".json")
        {
            DeviceLayoutSerializer.TryLoad(TestLayouts.KeyboardIso, out DeviceLayout? iso, out _).ShouldBeTrue();
            DeviceLayoutSerializer.Save(iso!, path);
        }
        else
            File.Copy(TestLayouts.XmlKeyboardIso, path);

        try
        {
            CustomPathLayoutProvider provider = new();
            provider.ConfigureDevice(Keyboard, path);

            ArtemisLayout layout = provider.GetDeviceLayout(Keyboard).ShouldNotBeNull();
            layout.IsValid.ShouldBeTrue();
            provider.ApplyLayout(Keyboard, layout);

            Keyboard.Layout.ShouldBeSameAs(layout);
            Keyboard.GetLed(LedId.Keyboard_NonUsBackslash, false).ShouldNotBeNull();
            Keyboard.GetLed(LedId.Keyboard_Backslash, false).ShouldBeNull();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
