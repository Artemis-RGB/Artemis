using System.Collections.Generic;
using System.Linq;
using Artemis.Core;
using Material.Icons;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels;

/// <summary>
///     Describes where settings are used, so authors notice settings that do nothing for users.
/// </summary>
public static class SettingUsages
{
    /// <summary>
    ///     Describes every place that uses the provided setting: the layers of a zone, the node scripts reading any other setting and
    ///     the settings and sections depending on it.
    /// </summary>
    public static List<SettingUsageViewModel> Describe(ProfileConfiguration configuration, ConfigurationInputItem item)
    {
        if (item is ConfigurationZoneItem zone)
        {
            return configuration.Profile?.GetAllLayers()
                .Where(l => l.ZoneId == zone.Id)
                .Select(l => new SettingUsageViewModel($"{l.Name} layer", MaterialIconKind.LayersOutline))
                .ToList() ?? [];
        }

        return
        [
            ..configuration.GetItemUsages(item).Select(Describe),
            ..configuration.ConfigurationSections
                .Where(s => s.DependsOnId == item.Id)
                .Select(s => new SettingUsageViewModel($"{s.Name} section · Depends on it", MaterialIconKind.CardOutline)),
            ..configuration.ConfigurationInputItems
                .Where(i => i.DependsOnId == item.Id)
                .Select(i => new SettingUsageViewModel($"{i.Name} · Depends on it", MaterialIconKind.ToggleSwitchOutline))
        ];
    }

    /// <summary>
    ///     Gets a warning when nothing uses the provided setting, so changing it would do nothing for users.
    /// </summary>
    public static string? GetWarning(ProfileConfiguration configuration, ConfigurationInputItem item)
    {
        // Without the profile loaded nothing can be found, rather say nothing than warn about everything
        if (configuration.Profile == null || Describe(configuration, item).Count > 0)
            return null;

        return item is ConfigurationZoneItem ? "No layers use this zone yet" : "Nothing reads this setting yet";
    }

    private static SettingUsageViewModel Describe(ConfigurationItemUsage usage)
    {
        if (usage.Element == null)
            return new SettingUsageViewModel(usage.Location, MaterialIconKind.FlashOutline);

        MaterialIconKind icon = usage.Location == "Display condition" ? MaterialIconKind.EyeOutline : MaterialIconKind.LinkVariant;
        return new SettingUsageViewModel($"{usage.Element.Name} · {usage.Location}", icon);
    }
}

/// <summary>
///     A place that uses a setting, as shown to the author.
/// </summary>
public record SettingUsageViewModel(string Text, MaterialIconKind Icon)
{
    public override string ToString()
    {
        return Text;
    }
}
