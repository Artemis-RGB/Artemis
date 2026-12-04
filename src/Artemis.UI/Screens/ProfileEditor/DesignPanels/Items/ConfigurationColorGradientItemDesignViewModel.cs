using Artemis.Core;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

public class ConfigurationColorGradientItemDesignViewModel(ConfigurationColorGradientItem item) : ConfigurationInputItemDesignViewModel<ConfigurationColorGradientItem, ColorGradient>(item)
{
    public ConfigurationColorGradientItem GradientItem { get; } = item;
}
