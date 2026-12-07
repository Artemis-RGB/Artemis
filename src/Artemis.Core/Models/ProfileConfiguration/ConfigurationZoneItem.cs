using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Artemis.Storage.Entities.Profile.Configuration;
using RGB.NET.Core;

namespace Artemis.Core;

/// <summary>
///     Represents a configuration item that decides which LEDs the layers assigned to it use.
/// </summary>
/// <remarks>
///     The value holds the LEDs picked per device, <see langword="null" /> or a device without an entry follows the
///     <see cref="Rules" />.
/// </remarks>
public class ConfigurationZoneItem : ConfigurationInputItem<ZoneLedSelection>
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ConfigurationZoneItem" /> class.
    /// </summary>
    public ConfigurationZoneItem()
    {
        Rules.CollectionChanged += RulesOnCollectionChanged;
    }

    /// <summary>
    ///     Gets the rules that pick the LEDs of the zone on devices without picked LEDs.
    /// </summary>
    public ObservableCollection<IAdaptionHint> Rules { get; } = [];

    /// <summary>
    ///     Gets or sets a value indicating whether the zone also takes every LED no other zone uses.
    /// </summary>
    public bool IncludeRemainingLeds
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets or sets the index of the color the zone is shown in, assigned when the zone joins a profile configuration.
    /// </summary>
    public int? ColorIndex
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets the LEDs of the zone on the provided devices.
    /// </summary>
    /// <param name="devices">The devices to pick LEDs from.</param>
    /// <param name="usedByOtherZones">The LEDs other zones use, left out of the remaining LEDs.</param>
    public List<ArtemisLed> GetLeds(List<ArtemisDevice> devices, IReadOnlySet<ArtemisLed> usedByOtherZones)
    {
        HashSet<ArtemisLed> ruleLeds = Rules.SelectMany(r => r.GetLeds(devices)).ToHashSet();
        if (IncludeRemainingLeds)
            ruleLeds.UnionWith(devices.SelectMany(d => d.Leds).Where(l => !usedByOtherZones.Contains(l)));

        if (Value == null)
            return ruleLeds.ToList();

        List<ArtemisLed> leds = [];
        foreach (ArtemisDevice device in devices)
        {
            if (Value.Devices.TryGetValue(device.Identifier, out List<string>? picked))
                leds.AddRange(device.Leds.Where(l => picked.Contains(l.RgbLed.Id.ToString())));
            else
                leds.AddRange(device.Leds.Where(ruleLeds.Contains));
        }

        return leds;
    }

    /// <summary>
    ///     Picks the provided LEDs on each of the provided devices, replacing what the user picked on them before.
    /// </summary>
    /// <param name="leds">The LEDs to pick, by device. A device with no LEDs is left out of the zone.</param>
    public void PickLeds(IReadOnlyDictionary<ArtemisDevice, IReadOnlyCollection<ArtemisLed>> leds)
    {
        ZoneLedSelection selection = Value?.Copy() ?? new ZoneLedSelection();
        foreach ((ArtemisDevice device, IReadOnlyCollection<ArtemisLed> deviceLeds) in leds)
            selection.Devices[device.Identifier] = deviceLeds.Where(l => l.Device == device).Select(l => l.RgbLed.Id.ToString()).Distinct().ToList();
        Value = selection;
    }

    /// <summary>
    ///     Makes the provided LEDs the LEDs the zone starts with on the provided devices, and replaces the rules for the
    ///     types of those devices with rules that pick the same kind of LEDs on other devices.
    /// </summary>
    /// <remarks>
    ///     Devices that aren't provided lose their default LEDs and follow the new rules. Rules for device types the
    ///     author doesn't have are kept, painting can't express those.
    /// </remarks>
    /// <param name="leds">The LEDs to start with, LEDs of devices that aren't provided are ignored.</param>
    /// <param name="devices">The devices of the author.</param>
    public void PickDefaultLeds(IReadOnlyCollection<ArtemisLed> leds, IReadOnlyCollection<ArtemisDevice> devices)
    {
        HashSet<ArtemisLed> picked = leds.ToHashSet();
        HashSet<RGBDeviceType> ownedTypes = devices.Select(d => d.DeviceType).ToHashSet();
        List<IAdaptionHint> rules = DetermineRules(picked, devices);
        rules.AddRange(Rules.Where(r => GetDeviceType(r) is { } type && type != RGBDeviceType.All && !ownedTypes.Contains(type)));

        Rules.Clear();
        foreach (IAdaptionHint rule in rules)
            Rules.Add(rule);
        DefaultValue = new ZoneLedSelection
        {
            Devices = devices.ToDictionary(d => d.Identifier, d => d.Leds.Where(picked.Contains).Select(l => l.RgbLed.Id.ToString()).ToList())
        };
    }

    /// <summary>
    ///     Lets the provided device follow the rules of the zone again.
    /// </summary>
    public void FollowRules(ArtemisDevice device)
    {
        if (Value == null || !Value.Devices.ContainsKey(device.Identifier))
            return;

        ZoneLedSelection selection = Value.Copy();
        selection.Devices.Remove(device.Identifier);
        Value = selection.Devices.Count > 0 ? selection : null;
    }

    /// <summary>
    ///     Determines whether the user picked the LEDs of the provided device instead of following the rules.
    /// </summary>
    public bool IsPicked(ArtemisDevice device)
    {
        return Value != null && Value.Devices.ContainsKey(device.Identifier);
    }

    /// <inheritdoc />
    protected override bool IsSameValue(ZoneLedSelection? a, ZoneLedSelection? b)
    {
        if (a == null || b == null)
            return a == b;
        return a.IsSameAs(b);
    }

    /// <inheritdoc />
    protected override ZoneLedSelection? CopyValue(ZoneLedSelection? value)
    {
        return value?.Copy();
    }

    internal override void Load(ConfigurationInputItemEntity entity)
    {
        base.Load(entity);
        if (entity is not ConfigurationZoneItemEntity zoneEntity)
            return;

        IncludeRemainingLeds = zoneEntity.IncludeRemainingLeds;
        ColorIndex = zoneEntity.ColorIndex;
        Rules.Clear();
        foreach (IAdaptionHint rule in zoneEntity.Rules.Select(LayerAdapter.LoadHint).OfType<IAdaptionHint>())
            Rules.Add(rule);
    }

    internal override void Save(ConfigurationInputItemEntity entity)
    {
        base.Save(entity);
        if (entity is not ConfigurationZoneItemEntity zoneEntity)
            return;

        zoneEntity.IncludeRemainingLeds = IncludeRemainingLeds;
        zoneEntity.ColorIndex = ColorIndex;
        zoneEntity.Rules = Rules.Select(r => r.GetEntry()).ToList();
    }

    /// <summary>
    ///     Gets the type of devices the provided rule picks LEDs from, <see langword="null" /> if it isn't limited to one type.
    /// </summary>
    public static RGBDeviceType? GetDeviceType(IAdaptionHint rule)
    {
        return rule switch
        {
            DeviceAdaptionHint device => device.DeviceType,
            LedsAdaptionHint leds => leds.DeviceType,
            KeyboardSectionAdaptionHint => RGBDeviceType.Keyboard,
            _ => null
        };
    }

    // Whole device types become device rules, partly picked types keep the same LED IDs on every device of the type
    private static List<IAdaptionHint> DetermineRules(HashSet<ArtemisLed> picked, IReadOnlyCollection<ArtemisDevice> devices)
    {
        if (devices.Count > 0 && devices.All(d => d.Leds.All(picked.Contains)))
            return [new DeviceAdaptionHint {DeviceType = RGBDeviceType.All}];

        List<IAdaptionHint> rules = [];
        foreach (IGrouping<RGBDeviceType, ArtemisDevice> type in devices.GroupBy(d => d.DeviceType).OrderBy(g => g.Key))
        {
            List<ArtemisLed> typeLeds = type.SelectMany(d => d.Leds).Where(picked.Contains).ToList();
            if (typeLeds.Count == 0)
                continue;

            if (type.All(d => d.Leds.All(picked.Contains)))
                rules.Add(new DeviceAdaptionHint {DeviceType = type.Key});
            else
                rules.Add(new LedsAdaptionHint {DeviceType = type.Key, LedIds = typeLeds.Select(l => l.RgbLed.Id).Distinct().Order().ToList()});
        }

        return rules;
    }

    // Forward changes to the rules as a change of the property so that they are picked up like any other change
    private void RulesOnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
        {
            foreach (INotifyPropertyChanged rule in e.OldItems.OfType<INotifyPropertyChanged>())
                rule.PropertyChanged -= RuleOnPropertyChanged;
        }

        if (e.NewItems != null)
        {
            foreach (INotifyPropertyChanged rule in e.NewItems.OfType<INotifyPropertyChanged>())
                rule.PropertyChanged += RuleOnPropertyChanged;
        }

        OnPropertyChanged(nameof(Rules));
    }

    private void RuleOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(Rules));
    }
}
