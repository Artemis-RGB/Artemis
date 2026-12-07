using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;
using Material.Icons;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using RGB.NET.Core;

namespace Artemis.UI.Screens.ProfileEditor.DesignPanels.Items;

/// <summary>
///     The inspector of a zone, where the author paints the LEDs the zone starts with.
/// </summary>
public partial class ConfigurationZoneItemDesignViewModel : ConfigurationItemDesignViewModel
{
    private static readonly RGBDeviceType[] AddableDeviceTypes =
    [
        RGBDeviceType.Keyboard, RGBDeviceType.Mouse, RGBDeviceType.Mousepad, RGBDeviceType.Headset, RGBDeviceType.HeadsetStand,
        RGBDeviceType.Keypad, RGBDeviceType.Speaker, RGBDeviceType.GameController, RGBDeviceType.LedStripe, RGBDeviceType.LedMatrix,
        RGBDeviceType.LedController, RGBDeviceType.Fan, RGBDeviceType.Cooler, RGBDeviceType.Mainboard, RGBDeviceType.GraphicsCard,
        RGBDeviceType.DRAM, RGBDeviceType.Monitor
    ];

    private readonly ProfileConfiguration _profileConfiguration;
    private readonly PreviewViewModel _preview;
    [Notify] private string _summary = string.Empty;
    [Notify] private IReadOnlyList<ZoneRuleLineViewModel> _otherSetups = [];
    [Notify] private IReadOnlyList<ZoneDeviceTypeOptionViewModel> _addableTypes = [];
    [Notify] private bool _isPainting;
    [Notify] private IReadOnlyList<ZoneLayerViewModel> _layers = [];
    [Notify] private IReadOnlyList<ZoneLayerViewModel> _addableLayers = [];
    private readonly Action<Layer, ConfigurationZoneItem?> _assignLayer;

    public ConfigurationZoneItemDesignViewModel(ConfigurationZoneItem item, ProfileConfiguration profileConfiguration, PreviewViewModel preview, Action<Layer, ConfigurationZoneItem?> assignLayer) : base(item)
    {
        _assignLayer = assignLayer;
        ZoneItem = item;
        _profileConfiguration = profileConfiguration;
        _preview = preview;

        Paint = ReactiveCommand.Create(() => _preview.StartEditing(ZoneItem, true));
        StopPainting = ReactiveCommand.Create(_preview.StopEditing);

        this.WhenActivated(d =>
        {
            Observable.FromEventPattern(h => _profileConfiguration.ConfigurationChanged += h, h => _profileConfiguration.ConfigurationChanged -= h)
                .Subscribe(_ => Update())
                .DisposeWith(d);
            _preview.WhenAnyValue(p => p.ZoneEditor)
                .Subscribe(e => IsPainting = e?.Zone == ZoneItem)
                .DisposeWith(d);

            // Painting ends with the inspector, otherwise the author would paint a zone they no longer see
            Disposable.Create(() =>
            {
                if (_preview.ZoneEditor?.Zone == ZoneItem)
                    _preview.StopEditing();
            }).DisposeWith(d);

            Update();
        });
    }

    public ConfigurationZoneItem ZoneItem { get; }
    public ReactiveCommand<Unit, Unit> Paint { get; }
    public ReactiveCommand<Unit, Unit> StopPainting { get; }

    /// <summary>
    ///     Gets or sets a value indicating whether the zone starts with the LEDs the author paints.
    /// </summary>
    public bool StartsOnPainted
    {
        get => !ZoneItem.IncludeRemainingLeds;
        set
        {
            if (value && ZoneItem.IncludeRemainingLeds)
                StartOn(false);
        }
    }

    /// <summary>
    ///     Gets or sets a value indicating whether the zone starts with every LED other zones leave free.
    /// </summary>
    public bool StartsOnRemaining
    {
        get => ZoneItem.IncludeRemainingLeds;
        set
        {
            if (value && !ZoneItem.IncludeRemainingLeds)
                StartOn(true);
        }
    }

    private void StartOn(bool remaining)
    {
        _preview.StopEditing();

        // Painted LEDs and remaining LEDs don't mix, a zone starts with one or the other
        ZoneItem.IncludeRemainingLeds = remaining;
        ZoneItem.PickDefaultLeds([], remaining ? [] : _preview.Devices);
        if (remaining)
            ZoneItem.DefaultValue = null;
        ZoneItem.ResetToDefault();

        this.RaisePropertyChanged(nameof(StartsOnPainted));
        this.RaisePropertyChanged(nameof(StartsOnRemaining));
        if (!remaining)
            _preview.StartEditing(ZoneItem, true);
    }

    private void Update()
    {
        List<ArtemisLed> leds = _profileConfiguration.ResolveZones(_preview.Devices.ToList()).GetValueOrDefault(ZoneItem.Id) ?? [];
        int devices = leds.Select(l => l.Device).Distinct().Count();
        Summary = leds.Count == 0
            ? "Nothing painted yet"
            : $"{leds.Count} {(leds.Count == 1 ? "LED" : "LEDs")} on {devices} {(devices == 1 ? "device" : "devices")}";

        List<ZoneRuleLineViewModel> otherSetups = ZoneItem.Rules.Select(r => new ZoneRuleLineViewModel(Describe(r), GetIcon(r), ReactiveCommand.Create(() => { ZoneItem.Rules.Remove(r); }))).ToList();
        OtherSetups = otherSetups.Count > 0 ? otherSetups : [new ZoneRuleLineViewModel("Nothing", MaterialIconKind.Minus, null)];

        // Device types the author has are painted, the others can only be added as a whole
        HashSet<RGBDeviceType> unavailable = _preview.Devices.Select(d => d.DeviceType).ToHashSet();
        unavailable.UnionWith(ZoneItem.Rules.OfType<DeviceAdaptionHint>().Select(r => r.DeviceType));
        AddableTypes = ZoneItem.Rules.OfType<DeviceAdaptionHint>().Any(r => r.DeviceType == RGBDeviceType.All)
            ? []
            : AddableDeviceTypes.Where(t => !unavailable.Contains(t))
                .Select(t => new ZoneDeviceTypeOptionViewModel(Capitalize(DescribeType(t)), ReactiveCommand.Create(() => ZoneItem.Rules.Add(new DeviceAdaptionHint {DeviceType = t}))))
                .ToList();

        UpdateLayers();
    }

    private void UpdateLayers()
    {
        List<Layer> layers = _profileConfiguration.Profile?.GetAllLayers() ?? [];
        Layers = layers.Where(l => l.ZoneId == ZoneItem.Id)
            .Select(l => new ZoneLayerViewModel(l.Name ?? "Unnamed layer", ReactiveCommand.Create(() => AssignLayer(l, null))))
            .ToList();

        // A layer is in one zone at most, picking a layer of another zone moves it here
        AddableLayers = layers.Where(l => l.ZoneId != ZoneItem.Id)
            .Select(l => new ZoneLayerViewModel(DescribeLayer(l), ReactiveCommand.Create(() => AssignLayer(l, ZoneItem))))
            .ToList();
    }

    private string DescribeLayer(Layer layer)
    {
        string name = layer.Name ?? "Unnamed layer";
        ConfigurationZoneItem? zone = _profileConfiguration.ConfigurationZoneItems.FirstOrDefault(z => z.Id == layer.ZoneId);
        return zone != null ? $"{name} (now in {zone.Name})" : name;
    }

    private void AssignLayer(Layer layer, ConfigurationZoneItem? zone)
    {
        _assignLayer(layer, zone);
        UpdateLayers();
    }

    private static string Describe(IAdaptionHint rule)
    {
        return rule switch
        {
            DeviceAdaptionHint {DeviceType: RGBDeviceType.All} => "Every device",
            DeviceAdaptionHint device => $"Every {DescribeType(device.DeviceType)}",
            LedsAdaptionHint {DeviceType: RGBDeviceType.Keyboard} leds => $"The same {Count(leds.LedIds.Count, "key", "keys")} on every keyboard",
            LedsAdaptionHint leds => $"The same {Count(leds.LedIds.Count, "LED", "LEDs")} on every {DescribeType(leds.DeviceType)}",
            KeyboardSectionAdaptionHint section => $"The {section.Section} keys on every keyboard",
            CategoryAdaptionHint category => $"Every {category.Category.ToString().ToLower()} device",
            SingleLedAdaptionHint led => $"The {led.LedId} LED",
            _ => rule.ToString() ?? rule.GetType().Name
        };
    }

    private static MaterialIconKind GetIcon(IAdaptionHint rule)
    {
        return ConfigurationZoneItem.GetDeviceType(rule) switch
        {
            RGBDeviceType.All => MaterialIconKind.Devices,
            RGBDeviceType.Keyboard => MaterialIconKind.KeyboardOutline,
            RGBDeviceType.Mouse => MaterialIconKind.MouseOutline,
            RGBDeviceType.Headset or RGBDeviceType.HeadsetStand => MaterialIconKind.HeadphonesBox,
            RGBDeviceType.LedStripe or RGBDeviceType.LedMatrix or RGBDeviceType.LedController => MaterialIconKind.LedStripVariant,
            RGBDeviceType.Fan or RGBDeviceType.Cooler => MaterialIconKind.Fan,
            RGBDeviceType.Speaker => MaterialIconKind.SpeakerMultiple,
            RGBDeviceType.Monitor => MaterialIconKind.Monitor,
            RGBDeviceType.GraphicsCard or RGBDeviceType.Mainboard or RGBDeviceType.DRAM => MaterialIconKind.Memory,
            _ => MaterialIconKind.Devices
        };
    }

    private static string Capitalize(string text)
    {
        return text.Length == 0 ? text : char.ToUpper(text[0]) + text[1..];
    }

    private static string Count(int count, string singular, string plural)
    {
        return count == 1 ? $"1 {singular}" : $"{count} {plural}";
    }

    private static string DescribeType(RGBDeviceType type)
    {
        return type switch
        {
            RGBDeviceType.LedStripe => "LED strip",
            RGBDeviceType.LedMatrix => "LED matrix",
            RGBDeviceType.Mainboard => "motherboard",
            RGBDeviceType.GraphicsCard => "graphics card",
            RGBDeviceType.DRAM => "memory stick",
            RGBDeviceType.HeadsetStand => "headset stand",
            RGBDeviceType.LedController => "LED controller",
            RGBDeviceType.GameController => "game controller",
            RGBDeviceType.Unknown => "other device",
            _ => type.ToString().ToLower()
        };
    }
}

/// <summary>
///     A line of what a zone covers on other setups, with a way to remove it.
/// </summary>
public record ZoneRuleLineViewModel(string Text, MaterialIconKind Icon, ReactiveCommand<Unit, Unit>? Remove)
{
    public bool CanRemove => Remove != null;
}

/// <summary>
///     A type of device the author can add to a zone without having one.
/// </summary>
public record ZoneDeviceTypeOptionViewModel(string Name, ReactiveCommand<Unit, Unit> Add)
{
    public override string ToString()
    {
        return Name;
    }
}

/// <summary>
///     A layer of a zone, or one that can be added to it.
/// </summary>
public record ZoneLayerViewModel(string Name, ReactiveCommand<Unit, Unit> Command);
