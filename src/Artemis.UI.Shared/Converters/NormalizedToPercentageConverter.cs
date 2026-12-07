using System;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace Artemis.UI.Shared.Converters;

/// <summary>
///     Converts a normalized value between 0 and 1 to a percentage between 0 and 100, and back.
/// </summary>
public class NormalizedToPercentageConverter : IValueConverter
{
    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            float f => Math.Round(f * 100.0, 1),
            double d => Math.Round(d * 100.0, 1),
            _ => 0.0
        };
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double percentage = value switch
        {
            double d => d,
            float f => f,
            decimal m => (double) m,
            _ => 0.0
        };

        // An emptied number box reports NaN, leave the value as it was
        if (!double.IsFinite(percentage))
            return BindingOperations.DoNothing;

        double normalized = Math.Clamp(percentage / 100.0, 0, 1);
        if (targetType == typeof(float) || targetType == typeof(float?))
            return MathF.Round((float) normalized, 3, MidpointRounding.AwayFromZero);
        return Math.Round(normalized, 3, MidpointRounding.AwayFromZero);
    }
}
