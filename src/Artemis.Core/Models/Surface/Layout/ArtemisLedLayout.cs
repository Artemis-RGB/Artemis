using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RGB.NET.Layout;

namespace Artemis.Core;

/// <summary>
///     Represents a LED layout decorated with extra Artemis-specific data
/// </summary>
public class ArtemisLedLayout
{
    internal ArtemisLedLayout(ArtemisLayout deviceLayout, LedLayout led)
    {
        DeviceLayout = deviceLayout;
        RgbLayout = led;
        LayoutCustomLedData = LayoutCustomDataReader.ReadLedData(led.CustomData);

        // Until a device picks its logical layout, XML layouts show the image of their first logical layout and JSON layouts their default image
        LayoutCustomLedDataLogicalLayout? defaultLogicalLayout = LayoutCustomLedData.LogicalLayouts?.FirstOrDefault();
        if (defaultLogicalLayout != null)
            ApplyImage(defaultLogicalLayout.Name, defaultLogicalLayout.Image);
        else
            ApplyImage(null, led.Image);
    }

    /// <summary>
    ///     Gets the device layout of this LED layout
    /// </summary>
    public ArtemisLayout DeviceLayout { get; }

    /// <summary>
    ///     Gets the RGB.NET LED Layout of this LED layout
    /// </summary>
    public LedLayout RgbLayout { get; }

    /// <summary>
    ///     Gets the name of the logical layout this LED belongs to
    /// </summary>
    public string? LogicalName { get; private set; }

    /// <summary>
    ///     Gets the image of the LED
    /// </summary>
    public Uri? Image { get; private set; }

    /// <summary>
    ///     Gets the custom layout data embedded in the RGB.NET layout, which holds the images of XML layouts
    /// </summary>
    public LayoutCustomLedData LayoutCustomLedData { get; }

    /// <summary>
    ///   Gets the logical layout names available for this LED
    /// </summary>
    public IEnumerable<string> GetLogicalLayoutNames()
    {
        if (LayoutCustomLedData.LogicalLayouts is {Count: > 0} logicalLayouts)
            return logicalLayouts.Where(l => l.Name != null).Select(l => l.Name!);
        return RgbLayout.Images.Keys;
    }

    internal void ApplyCustomLedData(ArtemisDevice artemisDevice)
    {
        string? logicalLayout = artemisDevice.LogicalLayout;

        if (LayoutCustomLedData.LogicalLayouts is {Count: > 0} logicalLayouts)
        {
            // XML layouts: the matching logical layout, else the one without a name if the device has no logical layout, else the first one with a name
            LayoutCustomLedDataLogicalLayout match = logicalLayouts
                .OrderByDescending(l => l.Name == logicalLayout)
                .ThenBy(l => l.Name == null)
                .First();
            ApplyImage(match.Name, match.Image);
        }
        else if (logicalLayout != null && RgbLayout.Images.TryGetValue(logicalLayout, out string? image))
        {
            // JSON layouts: the image of the matching logical layout, else the default image
            ApplyImage(logicalLayout, image);
        }
        else
        {
            ApplyImage(null, RgbLayout.Image);
        }
    }

    private void ApplyImage(string? logicalName, string? image)
    {
        string? layoutDirectory = Path.GetDirectoryName(DeviceLayout.FilePath);

        LogicalName = logicalName;
        // An empty image means the LED has no image for this logical layout
        if (layoutDirectory != null && !string.IsNullOrWhiteSpace(image))
            Image = new Uri(Path.Combine(layoutDirectory, image), UriKind.Absolute);
        else
            Image = null;
    }
}