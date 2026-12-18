using System.Collections.Concurrent;
using System.Text;
using System.Text.Json.Nodes;
using RGB.NET.Layout;
using RgbKeyboardLayoutType = RGB.NET.Core.KeyboardLayoutType;

namespace Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;

/// <summary>
///     Paths to the device layouts shipped with Artemis.Core, and test layouts shipped with the tests
/// </summary>
public static class TestLayouts
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "DefaultLayouts", "Artemis");
    private static readonly ConcurrentDictionary<string, Lazy<string>> IsoLayouts = new();

    /// <summary>
    ///     The full size keyboard shipped with Artemis, an ANSI layout with an ISO variant. Devices created from it are ANSI
    /// </summary>
    public static string KeyboardAnsi => Keyboard("Artemis L keyboard");

    /// <summary>
    ///     The ISO variant of <see cref="KeyboardAnsi" /> as a layout of its own, see <see cref="IsoKeyboard" />
    /// </summary>
    public static string KeyboardIso => IsoKeyboard("Artemis L keyboard");

    /// <summary>
    ///     The ISO file of the full size keyboard from when Artemis shipped XML layouts, a file per physical layout with the
    ///     images in the custom data
    /// </summary>
    public static string XmlKeyboardIso => Path.Combine(AppContext.BaseDirectory, "TestLayouts", "Artemis L keyboard-ISO.xml");

    /// <summary>
    ///     Gets the path to a keyboard layout shipped with Artemis by its name, like <c>Artemis L keyboard</c>
    /// </summary>
    public static string Keyboard(string name)
    {
        return Path.Combine(Root, "Keyboard", name + ".json");
    }

    /// <summary>
    ///     Gets the path to the ISO variant of a keyboard layout shipped with Artemis as a layout of its own, named like the
    ///     XML layouts of a physical layout were, like <c>Artemis L keyboard-ISO.json</c>.
    ///     <para>
    ///         Test devices are created from a layout without picking a variant, an ISO device needs a layout that is ISO.
    ///         It's written next to the shipped layout once per test run, so its images resolve.
    ///     </para>
    /// </summary>
    public static string IsoKeyboard(string name)
    {
        return IsoLayouts.GetOrAdd(name, n => new Lazy<string>(() =>
        {
            string path = Path.Combine(Root, "Keyboard", n + "-ISO.json");
            DeviceLayoutSerializer.Save(DeviceLayoutSerializer.Load(Keyboard(n)).GetVariant(RgbKeyboardLayoutType.ISO), path);
            return path;
        })).Value;
    }

    /// <summary>
    ///     Loads a layout with another model, a simulated device takes its model from its layout
    /// </summary>
    public static DeviceLayout LoadWithModel(string path, string model)
    {
        JsonObject json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json["model"] = model;
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(json.ToJsonString()));
        return DeviceLayoutSerializer.Load(stream, path);
    }

    /// <summary>
    ///     Gets the path to a headset layout shipped with Artemis by its number of LEDs: 1, 2 or 4
    /// </summary>
    public static string Headset(int leds)
    {
        return Path.Combine(Root, "Headset", leds == 1 ? "Artemis 1 LED headset.json" : $"Artemis {leds} LEDs headset.json");
    }

    /// <summary>
    ///     A strip of 20 small 3x3 LEDs, 4 units apart. Smaller than a canvas pixel at a render scale of 0.25
    /// </summary>
    public static string SmallLedStrip => Path.Combine(AppContext.BaseDirectory, "TestLayouts", "Test LED strip.xml");
}
