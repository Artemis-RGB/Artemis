using Artemis.Core;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

public class ConfigurationNumericItemDesignViewModel(ConfigurationNumericItem item) : ConfigurationInputItemDesignViewModel<ConfigurationNumericItem, Numeric>(item)
{
    private const int NumberBoxInput = 0;
    private const int SliderInput = 1;
    private const int DropdownInput = 2;

    public ConfigurationNumericItem NumericItem { get; } = item;

    /// <summary>
    ///     Gets or sets how users enter the value: a number box, a slider or a dropdown.
    /// </summary>
    public int InputMode
    {
        get => HasDropdown ? DropdownInput : NumericItem.Slider ? SliderInput : NumberBoxInput;
        set
        {
            if (value == DropdownInput)
            {
                if (!HasDropdown)
                {
                    AddDropdownValue();
                    AddDropdownValue();
                }
            }
            else
            {
                NumericItem.DropdownValues.Clear();
                NumericItem.Slider = value == SliderInput;
            }
        }
    }

    // A number box shows NaN as empty, use that to represent no minimum/maximum
    public double Minimum
    {
        get => NumericItem.Minimum ?? double.NaN;
        set => NumericItem.Minimum = double.IsNaN(value) ? null : value;
    }

    public double Maximum
    {
        get => NumericItem.Maximum ?? double.NaN;
        set => NumericItem.Maximum = double.IsNaN(value) ? null : value;
    }

    public double Step
    {
        get => NumericItem.Step ?? double.NaN;
        set => NumericItem.Step = double.IsNaN(value) || value <= 0 ? null : value;
    }

    /// <summary>
    ///     Gets the default value as shown next to the slider, with its unit.
    /// </summary>
    public string DefaultValueText => NumericItem.FormatValue(NumericItem.DefaultValue);

    /// <inheritdoc />
    protected override bool IsNumeric => true;

    /// <inheritdoc />
    protected override Numeric CreateDropdownValue(int number)
    {
        return number;
    }

    /// <inheritdoc />
    protected override void OnItemPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(ConfigurationNumericItem.Slider) or nameof(ConfigurationNumericItem.DropdownValues))
            this.RaisePropertyChanged(nameof(InputMode));
        else if (propertyName == nameof(ConfigurationNumericItem.Minimum))
            this.RaisePropertyChanged(nameof(Minimum));
        else if (propertyName == nameof(ConfigurationNumericItem.Maximum))
            this.RaisePropertyChanged(nameof(Maximum));
        else if (propertyName == nameof(ConfigurationNumericItem.Step))
            this.RaisePropertyChanged(nameof(Step));

        if (propertyName is nameof(ConfigurationNumericItem.DefaultValue) or nameof(ConfigurationNumericItem.Unit))
            this.RaisePropertyChanged(nameof(DefaultValueText));
    }
}
