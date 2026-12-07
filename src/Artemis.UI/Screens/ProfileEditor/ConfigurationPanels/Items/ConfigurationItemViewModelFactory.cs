using System;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;
using Artemis.UI.Shared;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;

public static class ConfigurationItemViewModelFactory
{
    /// <summary>
    ///     Creates the view model that shows the provided configuration item the way users see it.
    /// </summary>
    /// <param name="item">The item to show.</param>
    /// <param name="profileConfiguration">The profile configuration the item belongs to.</param>
    /// <param name="deviceService">The device service, zones list the devices of the user.</param>
    /// <param name="preview">The preview zones show and edit their LEDs on, if any.</param>
    public static ActivatableViewModelBase Create(IConfigurationItem item,
        ProfileConfiguration profileConfiguration,
        IDeviceService deviceService,
        PreviewViewModel? preview = null)
    {
        return item switch
        {
            ConfigurationTextItem textItem => new ConfigurationTextItemViewModel(textItem),
            ConfigurationStringItem stringItem => new ConfigurationStringItemViewModel(stringItem),
            ConfigurationBooleanItem booleanItem => new ConfigurationBooleanItemViewModel(booleanItem),
            ConfigurationNumericItem numberItem => new ConfigurationNumericItemViewModel(numberItem),
            ConfigurationSKColorItem colorItem => new ConfigurationSKColorItemViewModel(colorItem),
            ConfigurationColorGradientItem colorGradientItem => new ConfigurationColorGradientItemViewModel(colorGradientItem),
            ConfigurationZoneItem zoneItem => new ConfigurationZoneItemViewModel(zoneItem, profileConfiguration, deviceService, preview),
            _ => throw new ArgumentException($"Unknown configuration item type: {item.GetType()}")
        };
    }
}
