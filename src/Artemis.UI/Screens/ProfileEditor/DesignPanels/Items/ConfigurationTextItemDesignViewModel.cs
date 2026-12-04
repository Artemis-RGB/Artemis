using Artemis.Core;
using Artemis.UI.Shared;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

public class ConfigurationTextItemDesignViewModel(ConfigurationTextItem item) : ConfigurationItemDesignViewModel(item)
{
    public ConfigurationTextItem TextItem { get; } = item;
}

/// <summary>
///     The type specific part of the inspector of a configuration item.
/// </summary>
public abstract class ConfigurationItemDesignViewModel : ActivatableViewModelBase
{
    protected ConfigurationItemDesignViewModel(IConfigurationItem item)
    {
        Item = item;
    }

    public IConfigurationItem Item { get; }
}
