using System.Collections.Generic;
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
        string? json = await clipboard.TryGetValueAsync(DataFormat.CreateStringApplicationFormat(format));
        return json == null ? default : CoreJson.Deserialize<T>(json);
    }

    /// <summary>
    ///     Places JSON on the clipboard under the provided application specific <paramref name="format" />, replacing what
    ///     the clipboard held.
    /// </summary>
    /// <param name="clipboard">The clipboard to place the data on.</param>
    /// <param name="format">The application specific data format to store the JSON under.</param>
    /// <param name="json">The JSON to store.</param>
    public static async Task SetJsonAsync(this IClipboard clipboard, string format, string json)
    {
        DataTransferItem item = new();
        item.Set(DataFormat.CreateStringApplicationFormat(format), json);
        DataTransfer data = new();
        data.Add(item);
        await clipboard.SetDataAsync(data);
    }

    /// <summary>
    ///     Determines whether the clipboard holds data in the provided application specific <paramref name="format" />.
    /// </summary>
    /// <param name="clipboard">The clipboard to check.</param>
    /// <param name="format">The application specific data format to look for.</param>
    /// <returns><see langword="true" /> if the clipboard holds data in the format; otherwise <see langword="false" />.</returns>
    public static async Task<bool> ContainsFormatAsync(this IClipboard clipboard, string format)
    {
        IReadOnlyList<DataFormat> formats = await clipboard.GetDataFormatsAsync();
        return formats.Contains(DataFormat.CreateStringApplicationFormat(format));
    }
}
