using System;
using Artemis.Core;
using Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;
using Artemis.UI.Shared;
using Material.Icons;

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
            _ => throw new ArgumentException($"Unknown configuration item type: {item.GetType()}")
        };
    }

    public IConfigurationItem Item { get; }
    public ConfigurationSection Section { get; }

    /// <summary>
    ///     Gets the item as an item that accepts user input, <see langword="null" /> for a text block.
    /// </summary>
    public ConfigurationInputItem? InputItem { get; }

    public bool IsInputItem => InputItem != null;
    public ConfigurationItemDesignViewModel Body { get; }
    public string TypeName { get; }
    public MaterialIconKind Icon { get; }

    public void MoveUp()
    {
        _designer.MoveItem(Item, -1);
    }

    public void MoveDown()
    {
        _designer.MoveItem(Item, 1);
    }

    public void Duplicate()
    {
        _designer.DuplicateItem(Item);
    }

    public void Remove()
    {
        _designer.RemoveItem(Item);
    }
}
