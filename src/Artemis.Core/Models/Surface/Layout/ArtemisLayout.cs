using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using RGB.NET.Core;
using RGB.NET.Layout;
using RgbKeyboardLayoutType = RGB.NET.Core.KeyboardLayoutType;

namespace Artemis.Core;

/// <summary>
///     Represents a device layout decorated with extra Artemis-specific data
/// </summary>
public class ArtemisLayout
{
    private static readonly string DefaultLayoutPath = Path.Combine(Constants.ApplicationFolder, "DefaultLayouts", "Artemis");

    /// <summary>
    ///     Creates a new instance of the <see cref="ArtemisLayout" /> class
    /// </summary>
    /// <param name="filePath">The path of the layout file, JSON or XML</param>
    public ArtemisLayout(string filePath)
    {
        FilePath = filePath;
        Leds = [];
        IsDefaultLayout = filePath.StartsWith(DefaultLayoutPath);
        
        LoadLayout();
    }

    /// <summary>
    ///     Gets the file path the layout was (attempted to be) loaded from
    /// </summary>
    public string FilePath { get; }

    /// <summary>
    ///     Gets a boolean indicating whether a valid layout was loaded
    /// </summary>
    public bool IsValid { get; private set; }

    /// <summary>
    ///     Gets the reason loading the layout failed, including the line for invalid files, or <see langword="null" /> if it was
    ///     loaded
    /// </summary>
    public string? LoadError { get; private set; }

    /// <summary>
    ///     Gets the image of the device, that of <see cref="ResolvedLayout" />: a variant with images of its own has its own
    /// </summary>
    public Uri? Image { get; private set; }

    /// <summary>
    ///     Gets a list of LEDs this layout contains, those of <see cref="ResolvedLayout" />
    /// </summary>
    public List<ArtemisLedLayout> Leds { get; }

    /// <summary>
    ///     Gets the RGB.NET device layout as it was loaded, including the variants for keyboards with other physical layouts.
    ///     The images of XML layouts are converted to <see cref="DeviceLayout.Image" /> and <see cref="LedLayout.Images" />
    ///     like JSON layouts have them.
    /// </summary>
    public DeviceLayout RgbLayout { get; private set; } = null!;

    /// <summary>
    ///     Gets the RGB.NET device layout that is applied to devices: <see cref="RgbLayout" /> with the changes of
    ///     <see cref="Variant" />
    /// </summary>
    public DeviceLayout ResolvedLayout { get; private set; } = null!;

    /// <summary>
    ///     Gets the physical layout of the variant in <see cref="ResolvedLayout" />, or <see langword="null" /> if no variant
    ///     is applied
    /// </summary>
    public KeyboardLayoutType? Variant { get; private set; }

    /// <summary>
    ///     Gets the names of the logical layouts this layout has LED images for, like <c>US</c> or <c>DE</c>
    /// </summary>
    /// <remarks>
    ///     Includes the logical layout of the default images of an XML layout, which the conversion doesn't keep by name.
    /// </remarks>
    public IReadOnlyList<string> LogicalLayoutNames { get; private set; } = [];

    /// <summary>
    ///     Gets a boolean indicating whether this layout is a default layout or not
    /// </summary>
    public bool IsDefaultLayout { get; private set; }

    /// <summary>
    ///     Resolves the layout for a keyboard with the provided physical layout: <see cref="ResolvedLayout" />,
    ///     <see cref="Leds" /> and <see cref="Image" /> become those of the matching variant, or of the layout itself if it has
    ///     none
    /// </summary>
    /// <remarks>
    ///     JIS and ABNT keyboards are based on ISO and get the ISO variant if the layout has none of their own.
    /// </remarks>
    /// <param name="physicalLayout">The physical layout of the keyboard</param>
    public void ResolveVariant(KeyboardLayoutType physicalLayout)
    {
        if (!IsValid)
            return;

        KeyboardLayoutType? variant = GetVariant(physicalLayout);
        if (variant == Variant)
            return;

        Variant = variant;
        ResolvedLayout = variant != null ? RgbLayout.GetVariant((RgbKeyboardLayoutType) variant.Value) : RgbLayout;
        Leds.Clear();
        Leds.AddRange(ResolvedLayout.Leds.Select(l => new ArtemisLedLayout(this, l)));
        ApplyDeviceImage();
    }

    /// <summary>
    ///     Applies the layout inside a LED configuration of the device, on top of the LEDs as the device provider created them
    /// </summary>
    /// <param name="builder">The builder of the configuration</param>
    /// <param name="createMissingLeds">Whether to add LEDs of the layout the device doesn't have</param>
    /// <param name="removeExcessiveLeds">Whether to remove LEDs of the device the layout doesn't have</param>
    /// <param name="createdLeds">
    ///     LEDs a previous layout created, which the device provider doesn't have: they're used again if this layout creates them
    ///     too and removed otherwise
    /// </param>
    internal void ApplyTo(LedCollection.Builder builder, bool createMissingLeds, bool removeExcessiveLeds, ISet<LedId> createdLeds)
    {
        Size deviceSize = new(MathF.Round(ResolvedLayout.Width), MathF.Round(ResolvedLayout.Height));

        builder.SetDeviceSize(deviceSize);
        builder.SetMetadata(ResolvedLayout.CustomData);

        HashSet<LedId> ledIds = [];
        foreach (LedLayout layoutLed in ResolvedLayout.Leds)
        {
            if (layoutLed.LedId is not { } ledId)
                continue;

            ledIds.Add(ledId);

            Led? led = builder[ledId];
            if (led != null && createdLeds.Contains(ledId))
            {
                // Created by a previous layout, only kept if this one creates it as well
                if (!createMissingLeds)
                    continue;
                createdLeds.Remove(ledId);
            }
            else if (led == null && createMissingLeds)
                led = builder.Add(ledId, new Point(), new Size());

            if (led != null)
            {
                builder.Place(led, new Point(layoutLed.X, layoutLed.Y), new Size(layoutLed.Width, layoutLed.Height), layoutLed.Shape, layoutLed.ShapeData);
                builder.SetMetadata(led, layoutLed.CustomData);
            }
        }

        foreach (LedId ledId in createdLeds)
            builder.Remove(ledId);

        if (removeExcessiveLeds)
        {
            List<LedId> ledsToRemove = builder.Leds.Select(led => led.Id).Where(id => !ledIds.Contains(id)).ToList();
            foreach (LedId led in ledsToRemove)
                builder.Remove(led);
        }

        List<Led> deviceLeds = builder.Leds.ToList();
        foreach (Led led in deviceLeds)
        {
            float x = led.Location.X;
            float y = led.Location.Y;

            // Try to move the LED if it falls outside the boundaries of the layout
            if (led.Location.X + led.Size.Width > deviceSize.Width)
                x -= led.Location.X + led.Size.Width - deviceSize.Width;

            if (led.Location.Y + led.Size.Height > deviceSize.Height)
                y -= led.Location.Y + led.Size.Height - deviceSize.Height;

            // If not possible because it's too large we'll have to drop it to avoid rendering issues
            if (x < 0 || y < 0)
                builder.Remove(led.Id);
            else
                builder.Place(led, new Point(x, y), led.Size);
        }
    }

    internal static ArtemisLayout? GetDefaultLayout(ArtemisDevice device)
    {
        if (device.DeviceType == RGBDeviceType.Keyboard)
        {
            // XL layout is defined by its programmable macro keys
            if (device.Leds.Any(l => l.RgbLed.Id >= LedId.Keyboard_Programmable1 && l.RgbLed.Id <= LedId.Keyboard_Programmable32))
            {
                if (device.PhysicalLayout == KeyboardLayoutType.ANSI)
                    return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Keyboard", "Artemis XL keyboard-ANSI.xml"));
                return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Keyboard", "Artemis XL keyboard-ISO.xml"));
            }

            // L layout is defined by its numpad
            if (device.Leds.Any(l => l.RgbLed.Id >= LedId.Keyboard_NumLock && l.RgbLed.Id <= LedId.Keyboard_NumPeriodAndDelete))
            {
                if (device.PhysicalLayout == KeyboardLayoutType.ANSI)
                    return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Keyboard", "Artemis L keyboard-ANSI.xml"));
                return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Keyboard", "Artemis L keyboard-ISO.xml"));
            }

            // No numpad will result in TKL
            if (device.PhysicalLayout == KeyboardLayoutType.ANSI)
                return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Keyboard", "Artemis TKL keyboard-ANSI.xml"));
            return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Keyboard", "Artemis TKL keyboard-ISO.xml"));
        }

        // if (device.DeviceType == RGBDeviceType.Mouse)
        // {
        //     if (device.Leds.Count == 1)
        //     {
        //         if (device.Leds.Any(l => l.RgbLed.Id == LedId.Logo))
        //             return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Mouse", "1 LED mouse logo.xml"), LayoutSource.Default);
        //         return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Mouse", "1 LED mouse.xml"), LayoutSource.Default);
        //     }
        //     if (device.Leds.Any(l => l.RgbLed.Id == LedId.Logo))
        //         return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Mouse", "4 LED mouse logo.xml"), LayoutSource.Default);
        //     return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Mouse", "4 LED mouse.xml"), LayoutSource.Default);
        // }

        if (device.DeviceType == RGBDeviceType.Headset)
        {
            if (device.Leds.Count == 1)
                return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Headset", "Artemis 1 LED headset.xml"));
            if (device.Leds.Count == 2)
                return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Headset", "Artemis 2 LEDs headset.xml"));
            return new ArtemisLayout(Path.Combine(DefaultLayoutPath, "Headset", "Artemis 4 LEDs headset.xml"));
        }

        return null;
    }

    private void LoadLayout()
    {
        if (DeviceLayoutSerializer.TryLoad(FilePath, out DeviceLayout? deviceLayout, out LayoutError? error))
        {
            // XML layouts keep their images in custom data, the conversion turns them into the images JSON layouts have.
            // Layouts without such custom data, like JSON layouts, stay as they are.
            List<string> xmlLogicalLayoutNames = GetXmlLogicalLayoutNames(deviceLayout);
            RgbLayout = LegacyLayoutConverter.Convert(deviceLayout);
            IsValid = true;
            LogicalLayoutNames = xmlLogicalLayoutNames
                .Concat(RgbLayout.Leds.Concat(RgbLayout.Variants.Values.SelectMany(v => v.Leds)).SelectMany(l => l.Images.Keys))
                .Distinct()
                .ToList();
        }
        else
        {
            RgbLayout = new DeviceLayout();
            IsValid = false;
            LoadError = error.ToString();
        }

        ResolvedLayout = RgbLayout;
        if (IsValid)
            Leds.AddRange(RgbLayout.Leds.Select(l => new ArtemisLedLayout(this, l)));

        ApplyDeviceImage();
    }

    private void ApplyDeviceImage()
    {
        if (!IsValid || string.IsNullOrWhiteSpace(ResolvedLayout.Image))
        {
            Image = null;
            return;
        }

        Uri layoutDirectory = new(Path.GetDirectoryName(FilePath)! + "/", UriKind.Absolute);
        Image = new Uri(layoutDirectory, new Uri(ResolvedLayout.Image, UriKind.Relative));
    }

    // The conversion keeps the images of the logical layout most LEDs have as their images without a name, the names of
    // the logical layouts are read before
    private static List<string> GetXmlLogicalLayoutNames(DeviceLayout layout)
    {
        return layout.Leds.Concat(layout.Variants.Values.SelectMany(v => v.Leds))
            .Select(l => (l.CustomData as XElement)?.Element("LogicalLayouts"))
            .OfType<XElement>()
            .SelectMany(l => l.Elements("LogicalLayout"))
            .Select(l => l.Attribute("Name")?.Value.Trim())
            .OfType<string>()
            .Where(n => n.Length > 0)
            .Distinct()
            .ToList();
    }

    private KeyboardLayoutType? GetVariant(KeyboardLayoutType physicalLayout)
    {
        if (physicalLayout != KeyboardLayoutType.Unknown && RgbLayout.Variants.ContainsKey((RgbKeyboardLayoutType) physicalLayout))
            return physicalLayout;
        if (physicalLayout is KeyboardLayoutType.JIS or KeyboardLayoutType.ABNT && RgbLayout.Variants.ContainsKey(RgbKeyboardLayoutType.ISO))
            return KeyboardLayoutType.ISO;
        return null;
    }

    /// <summary>
    ///     Gets the paths of all images the layout refers to, relative to the layout file: the device image and the LED images,
    ///     of every logical layout and every variant
    /// </summary>
    public IEnumerable<string> GetImagePaths()
    {
        if (!IsValid)
            return [];

        IEnumerable<LedLayout> leds = RgbLayout.Leds.Concat(RgbLayout.Variants.Values.SelectMany(v => v.Leds));
        return new[] {RgbLayout.Image}
            .Concat(RgbLayout.Images.Values)
            .Concat(RgbLayout.Variants.Values.SelectMany(v => v.Images.Values.Prepend(v.Image)))
            .Concat(leds.SelectMany(l => l.Images.Values.Prepend(l.Image)))
            .OfType<string>()
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Saves the layout as a JSON layout, with its variants and the images of XML layouts converted, and copies the images
    ///     it refers to next to it, at the same paths relative to the layout
    /// </summary>
    /// <remarks>Images that don't exist are left out, the layout still refers to them.</remarks>
    /// <param name="path">The path of the JSON file to create</param>
    public void Export(string path)
    {
        if (!IsValid)
            throw new ArtemisCoreException($"Cannot export the layout {FilePath} because it isn't valid: {LoadError}");

        string sourceDirectory = Path.GetDirectoryName(Path.GetFullPath(FilePath))!;
        string targetDirectory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(targetDirectory);
        DeviceLayoutSerializer.Save(RgbLayout, path);

        foreach (string imagePath in GetImagePaths())
        {
            string source = Path.GetFullPath(Path.Combine(sourceDirectory, imagePath));
            string target = Path.GetFullPath(Path.Combine(targetDirectory, imagePath));
            if (!File.Exists(source) || string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
                continue;

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, true);
        }
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return FilePath;
    }
}