namespace Artemis.Core;

/// <summary>
///     Represents a configuration item that accepts numeric input from the user.
/// </summary>
public class ConfigurationNumericItem : ConfigurationInputItem<Numeric>
{
    /// <summary>
    ///     Gets or sets the minimum value the user can enter, or <see langword="null" /> for no minimum.
    /// </summary>
    public Numeric? Minimum
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets or sets the maximum value the user can enter, or <see langword="null" /> for no maximum.
    /// </summary>
    public Numeric? Maximum
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets or sets a value indicating whether the value is entered using a slider instead of a number box.
    /// </summary>
    public bool Slider
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets or sets the step the value moves in, or <see langword="null" /> to allow any value.
    /// </summary>
    public Numeric? Step
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets or sets the unit shown after the value, such as % or ms.
    /// </summary>
    public string? Unit
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Formats the provided value with the unit of this item.
    /// </summary>
    public string FormatValue(Numeric value)
    {
        string number = ((float) value).ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
        if (string.IsNullOrWhiteSpace(Unit))
            return number;

        // Symbols like % and ° go right after the number, words get a space
        string unit = Unit.Trim();
        return unit.Length == 1 && !char.IsLetter(unit[0]) ? number + unit : $"{number} {unit}";
    }
}