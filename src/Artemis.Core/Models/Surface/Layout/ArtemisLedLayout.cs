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

        // Until a device picks its logical layout, the LED shows its default image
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
    ///     Gets the names of the logical layouts this LED has an image of its own for, other than its default image
    /// </summary>
    /// <remarks>
    ///     The logical layouts of the whole layout, including the one of the default images, are in
    ///     <see cref="ArtemisLayout.LogicalLayoutNames" />.
    /// </remarks>
    public IEnumerable<string> GetLogicalLayoutNames()
    {
        return RgbLayout.Images.Keys;
    }

    internal void ApplyLogicalLayout(ArtemisDevice artemisDevice)
    {
        // The image of the matching logical layout, else the default image
        string? logicalLayout = artemisDevice.LogicalLayout;
        if (logicalLayout != null && RgbLayout.Images.TryGetValue(logicalLayout, out string? image))
            ApplyImage(logicalLayout, image);
        else
            ApplyImage(null, RgbLayout.Image);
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