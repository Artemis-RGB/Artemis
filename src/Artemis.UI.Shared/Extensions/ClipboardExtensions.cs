using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Artemis.Core;
using Avalonia.Input;
using Avalonia.Input.Platform;

namespace Artemis.UI.Shared.Extensions;

/// <summary>
///     Provides extension methods for Avalonia's <see cref="IClipboard" /> type.
/// </summary>
public static class ClipboardExtensions
{
    private static readonly ConcurrentDictionary<string, DataFormat<string>> Formats = new();

    /// <summary>
    ///     Serializes <paramref name="value" /> to JSON and places it on the clipboard under the provided format.
    /// </summary>
    /// <param name="clipboard">The clipboard to place the data on.</param>
    /// <param name="format">The data format to store the data under, letters, digits, dots and hyphens only.</param>
    /// <param name="value">The value to serialize.</param>
    public static async Task SetJsonAsync<T>(this IClipboard clipboard, string format, T value)
    {
        await clipboard.SetValueAsync(GetFormat(format), CoreJson.Serialize(value));
    }

    /// <summary>
    ///     Retrieves clipboard JSON data representing <typeparamref name="T" /> and deserializes it into an instance of
    ///     <typeparamref name="T" />.
    /// </summary>
    /// <param name="clipboard">The clipboard to retrieve the data off.</param>
    /// <param name="format">The data format to retrieve data for.</param>
    /// <typeparam name="T">The type of data to retrieve</typeparam>
    /// <returns>
    ///     The resulting value or if the clipboard did not contain data for the provided <paramref name="format" />;
    ///     <see langword="null" />.
    /// </returns>
    public static async Task<T?> GetJsonAsync<T>(this IClipboard clipboard, string format)
    {
        string? json = await clipboard.TryGetValueAsync(GetFormat(format));
        return string.IsNullOrEmpty(json) ? default : CoreJson.Deserialize<T>(json);
    }

    /// <summary>
    ///     Determines whether the clipboard holds JSON data placed under the provided format.
    /// </summary>
    /// <param name="clipboard">The clipboard to check.</param>
    /// <param name="format">The data format to look for.</param>
    public static async Task<bool> ContainsJsonAsync(this IClipboard clipboard, string format)
    {
        return (await clipboard.GetDataFormatsAsync()).Contains(GetFormat(format));
    }

    private static DataFormat<string> GetFormat(string format)
    {
        return Formats.GetOrAdd(format, DataFormat.CreateStringApplicationFormat);
    }
}
