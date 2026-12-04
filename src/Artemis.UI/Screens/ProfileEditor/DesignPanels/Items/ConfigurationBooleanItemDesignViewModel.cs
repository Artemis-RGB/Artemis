using Artemis.Core;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

public class ConfigurationBooleanItemDesignViewModel(ConfigurationBooleanItem item) : ConfigurationInputItemDesignViewModel<ConfigurationBooleanItem, bool>(item)
{
    public ConfigurationBooleanItem BooleanItem { get; } = item;
}
