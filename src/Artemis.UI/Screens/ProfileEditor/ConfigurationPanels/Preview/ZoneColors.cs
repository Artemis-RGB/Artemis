using System.Linq;
using Artemis.Core;
using Avalonia.Media;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;

/// <summary>
///     Gives each zone of a profile its own color, so zones can be told apart on the preview.
/// </summary>
public static class ZoneColors
{
    // Teal first, it matches the accent color of Artemis
    private static readonly Color[] Palette =
    [
        Color.Parse("#01D4B9"),
        Color.Parse("#F59E0B"),
        Color.Parse("#A78BFA"),
        Color.Parse("#38BDF8"),
        Color.Parse("#FB7185"),
        Color.Parse("#A3E635")
    ];

    /// <summary>
    ///     Gets the color of the zone.
    /// </summary>
    public static Color Get(ProfileConfiguration configuration, ConfigurationZoneItem zone)
    {
        int index = zone.ColorIndex ?? configuration.ConfigurationZoneItems.ToList().IndexOf(zone);
        return Palette[(index < 0 ? 0 : index) % Palette.Length];
    }
}
