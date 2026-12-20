using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core;

/// <summary>
///     Finds the layout file of a device in a folder of layouts, the way <see cref="DeviceProviders.DeviceProvider.LoadLayout" />
///     looks for it.
/// </summary>
internal static class LayoutFileFinder
{
    private static readonly EnumerationOptions JsonFiles = new() {MatchType = MatchType.Simple, MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true};
    private static readonly Lock CacheLock = new();
    private static readonly Dictionary<string, CachedLayout> Cache = [];

    /// <summary>
    ///     Looks for the layout file of a device in the provided folder, in this order:
    ///     <list type="number">
    ///         <item>a JSON layout listing the USB ID of the device, the USB ID tells variants of a model apart</item>
    ///         <item><c>{name}.json</c>, which contains the variants of keyboards for other physical layouts</item>
    ///         <item><c>{name}-{physical layout}.json</c> and <c>{name}-{physical layout}.xml</c>, for keyboards only</item>
    ///         <item><c>{name}.xml</c></item>
    ///         <item>a JSON layout listing the model of the device as its model or one of its other models</item>
    ///     </list>
    ///     Of several JSON layouts that fit, the first by file name wins. For keyboards, files named for another physical
    ///     layout like <c>{name}-ISO.json</c> for an ANSI keyboard are left out of the searches by USB ID and model.
    /// </summary>
    /// <param name="directory">The folder to look in</param>
    /// <param name="name">The file name of the layout, an extension is ignored</param>
    /// <param name="physicalLayout">The physical layout of a keyboard, or <see langword="null" /> for other devices</param>
    /// <param name="model">The model of the device</param>
    /// <param name="usbId">The USB ID of the device, if its provider knows it</param>
    /// <returns>The path of the layout file, or <see langword="null" /> if there is none</returns>
    public static string? Find(string directory, string name, string? physicalLayout, string? model, UsbId? usbId)
    {
        if (!Directory.Exists(directory))
            return null;

        if (usbId is UsbId id && FindJson(directory, physicalLayout, layout => layout.UsbIds.Contains(id)) is { } byUsbId)
            return byUsbId;

        name = RemoveExtension(name);
        IEnumerable<string> fileNames = physicalLayout == null
            ? [name + ".json", name + ".xml"]
            : [name + ".json", $"{name}-{physicalLayout}.json", $"{name}-{physicalLayout}.xml", name + ".xml"];
        foreach (string fileName in fileNames)
        {
            string path = Path.Combine(directory, fileName);
            if (File.Exists(path))
                return path;
        }

        if (string.IsNullOrWhiteSpace(model))
            return null;
        return FindJson(directory, physicalLayout, layout => string.Equals(layout.Model, model, StringComparison.OrdinalIgnoreCase) || layout.Models.Contains(model, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Removes a <c>.json</c> or <c>.xml</c> extension from a layout file name, names of plugins built before layouts
    ///     could be JSON include one
    /// </summary>
    public static string RemoveExtension(string name)
    {
        string extension = Path.GetExtension(name);
        return extension.Equals(".json", StringComparison.OrdinalIgnoreCase) || extension.Equals(".xml", StringComparison.OrdinalIgnoreCase)
            ? name[..^extension.Length]
            : name;
    }

    private static string? FindJson(string directory, string? physicalLayout, Func<DeviceLayout, bool> predicate)
    {
        foreach (FileInfo file in new DirectoryInfo(directory).EnumerateFiles("*.json", JsonFiles).OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            if (IsForOtherPhysicalLayout(file, physicalLayout))
                continue;

            DeviceLayout? layout = Load(file);
            if (layout != null && predicate(layout))
                return file.FullName;
        }

        return null;
    }

    // A file named for one physical layout applies to keyboards of that physical layout only, like it did when they were
    // found by name only. Others get the default layout instead of one with the wrong keys.
    private static bool IsForOtherPhysicalLayout(FileInfo file, string? physicalLayout)
    {
        if (physicalLayout == null)
            return false;

        string name = Path.GetFileNameWithoutExtension(file.Name);
        int separator = name.LastIndexOf('-');
        if (separator < 0)
            return false;

        string suffix = name[(separator + 1)..];
        return !suffix.Equals(physicalLayout, StringComparison.OrdinalIgnoreCase)
               && Enum.TryParse(suffix, true, out KeyboardLayoutType type)
               && type != KeyboardLayoutType.Unknown
               && !int.TryParse(suffix, out _);
    }

    // Looking for a device loads every JSON layout of the folder, only files that changed since are loaded again
    private static DeviceLayout? Load(FileInfo file)
    {
        lock (CacheLock)
        {
            if (Cache.TryGetValue(file.FullName, out CachedLayout? cached) && cached.LastWriteTime == file.LastWriteTimeUtc)
                return cached.Layout;
        }

        DeviceLayoutSerializer.TryLoad(file.FullName, out DeviceLayout? layout, out _);
        lock (CacheLock)
        {
            Cache[file.FullName] = new CachedLayout(file.LastWriteTimeUtc, layout);
        }

        return layout;
    }

    private sealed record CachedLayout(DateTime LastWriteTime, DeviceLayout? Layout);
}
