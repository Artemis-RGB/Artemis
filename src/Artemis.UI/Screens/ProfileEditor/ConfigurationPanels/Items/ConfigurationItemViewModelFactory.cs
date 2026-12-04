using System;
using Artemis.Core;
using Artemis.UI.Shared;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;

public static class ConfigurationItemViewModelFactory
{
    /// <summary>
    ///     Creates the view model that shows the provided configuration item the way users see it.
    /// </summary>
    public static ActivatableViewModelBase Create(IConfigurationItem item)
    {
        return item switch
        {
            ConfigurationTextItem textItem => new ConfigurationTextItemViewModel(textItem),
            ConfigurationStringItem stringItem => new ConfigurationStringItemViewModel(stringItem),
            ConfigurationBooleanItem booleanItem => new ConfigurationBooleanItemViewModel(booleanItem),
            ConfigurationNumericItem numberItem => new ConfigurationNumericItemViewModel(numberItem),
            ConfigurationSKColorItem colorItem => new ConfigurationSKColorItemViewModel(colorItem),
            ConfigurationColorGradientItem colorGradientItem => new ConfigurationColorGradientItemViewModel(colorGradientItem),
            _ => throw new ArgumentException($"Unknown configuration item type: {item.GetType()}")
        };
    }
}
