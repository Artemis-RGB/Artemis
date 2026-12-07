using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Artemis.Core;
using Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;
using Artemis.UI.Shared;
using Material.Icons;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Inspector;

/// <summary>
///     The inspector of the selected configuration item.
/// </summary>
public class ItemInspectorViewModel : ActivatableViewModelBase
{
    private readonly DesignProfileViewModel _designer;

    public ItemInspectorViewModel(IConfigurationItem item, ConfigurationSection section, DesignProfileViewModel designer)
    {
        _designer = designer;
        Item = item;
        Section = section;
        InputItem = item as ConfigurationInputItem;

        (Body, TypeName, Icon) = item switch
        {
            ConfigurationTextItem textItem => ((ConfigurationItemDesignViewModel) new ConfigurationTextItemDesignViewModel(textItem), "Text block", MaterialIconKind.TextBoxOutline),
            ConfigurationStringItem {DropdownValues.Count: > 0} stringItem => (new ConfigurationStringItemDesignViewModel(stringItem), "Choice", MaterialIconKind.FormDropdown),
            ConfigurationStringItem stringItem => (new ConfigurationStringItemDesignViewModel(stringItem), "Text", MaterialIconKind.FormTextbox),
            ConfigurationBooleanItem booleanItem => (new ConfigurationBooleanItemDesignViewModel(booleanItem), "On/off", MaterialIconKind.ToggleSwitchOutline),
            ConfigurationNumericItem numberItem => (new ConfigurationNumericItemDesignViewModel(numberItem), "Number", MaterialIconKind.Numeric),
            ConfigurationSKColorItem colorItem => (new ConfigurationSKColorItemDesignViewModel(colorItem), "Color", MaterialIconKind.PaletteOutline),
            ConfigurationColorGradientItem colorGradientItem => (new ConfigurationColorGradientItemDesignViewModel(colorGradientItem), "Gradient", MaterialIconKind.GradientHorizontal),
            ConfigurationZoneItem zoneItem => (new ConfigurationZoneItemDesignViewModel(zoneItem, section.ProfileConfiguration, designer.PreviewViewModel, designer.AssignLayerToZone), "Zone", MaterialIconKind.SelectGroup),
            _ => throw new ArgumentException($"Unknown configuration item type: {item.GetType()}")
        };

        Usages = InputItem != null && IsReadableInNodes ? SettingUsages.Describe(section.ProfileConfiguration, InputItem) : [];

        if (InputItem != null)
        {
            ConfigurationInputItem inputItem = InputItem;
            Dependency = new DependencyPickerViewModel(
                section.ProfileConfiguration.ConfigurationInputItems.Where(i => i != inputItem),
                () => inputItem.DependsOnId,
                () => inputItem.DependsOnValue,
                (id, value) =>
                {
                    inputItem.DependsOnId = id;
                    inputItem.DependsOnValue = value;
                },
                "Users still see this setting, dimmed until it applies."
            );
        }
    }

    /// <summary>
    ///     Gets the picker for the setting this setting depends on, <see langword="null" /> for a text block.
    /// </summary>
    public DependencyPickerViewModel? Dependency { get; }

    /// <summary>
    ///     Gets the places node scripts read the value of this setting.
    /// </summary>
    public IReadOnlyList<SettingUsageViewModel> Usages { get; }

    public bool IsUnused => IsReadableInNodes && Usages.Count == 0;

    public IConfigurationItem Item { get; }
    public ConfigurationSection Section { get; }

    /// <summary>
    ///     Gets the item as an item that accepts user input, <see langword="null" /> for a text block.
    /// </summary>
    public ConfigurationInputItem? InputItem { get; }

    public bool IsInputItem => InputItem != null;

    /// <summary>
    ///     Gets a value indicating whether node scripts can read the value of the item, everything but zones and text blocks.
    /// </summary>
    public bool IsReadableInNodes => InputItem is not null and not ConfigurationZoneItem;
    public ConfigurationItemDesignViewModel Body { get; }
    public string TypeName { get; }
    public MaterialIconKind Icon { get; }

    public void Duplicate()
    {
        _designer.DuplicateItem(Item);
    }

    public async Task Remove()
    {
        await _designer.RemoveItem(Item);
    }
}
