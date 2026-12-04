using Artemis.Core;
using SkiaSharp;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

public class ConfigurationSKColorItemDesignViewModel(ConfigurationSKColorItem item) : ConfigurationInputItemDesignViewModel<ConfigurationSKColorItem, SKColor>(item)
{
    public ConfigurationSKColorItem ColorItem { get; } = item;
}
