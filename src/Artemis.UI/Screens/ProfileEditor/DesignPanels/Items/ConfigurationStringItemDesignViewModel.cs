using Artemis.Core;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

public class ConfigurationStringItemDesignViewModel(ConfigurationStringItem item) : ConfigurationInputItemDesignViewModel<ConfigurationStringItem, string>(item)
{
    private const int TextBoxInput = 0;
    private const int DropdownInput = 1;

    public ConfigurationStringItem StringItem { get; } = item;

    /// <summary>
    ///     Gets or sets how users enter the value: a text box or a dropdown.
    /// </summary>
    public int InputMode
    {
        get => HasDropdown ? DropdownInput : TextBoxInput;
        set
        {
            if (value == DropdownInput && !HasDropdown)
            {
                AddDropdownValue();
                AddDropdownValue();
            }
            else if (value == TextBoxInput)
            {
                StringItem.DropdownValues.Clear();
            }
        }
    }

    /// <inheritdoc />
    protected override string CreateDropdownValue(int number)
    {
        return $"option-{number}";
    }

    /// <inheritdoc />
    protected override void OnItemPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(ConfigurationStringItem.DropdownValues))
            this.RaisePropertyChanged(nameof(InputMode));
    }
}
