using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.UI.Shared;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;

/// <summary>
///     Edits which LEDs a zone covers, by clicking and dragging on the preview.
/// </summary>
public partial class ZoneEditorViewModel : ViewModelBase, IDisposable
{
    private static readonly (string Name, KeyboardSection Section)[] ShortcutSections =
    [
        ("WASD", KeyboardSection.Movement),
        ("F-keys", KeyboardSection.FunctionKeys),
        ("Number row", KeyboardSection.NumberKeys),
        ("Numpad", KeyboardSection.NumPad),
        ("Arrows", KeyboardSection.ArrowKeys),
        ("Media keys", KeyboardSection.MediaKeys)
    ];

    private readonly ProfileConfiguration _configuration;
    private readonly List<ArtemisDevice> _devices;
    private readonly bool _authoring;
    private readonly Stack<Action> _undo = new();
    private readonly IDisposable _subscription;
    private HashSet<ArtemisLed> _zoneLeds = [];

    [Notify] private IReadOnlySet<ArtemisLed> _selectedLeds = new HashSet<ArtemisLed>();
    [Notify] private IReadOnlyDictionary<ArtemisLed, IReadOnlyList<Color>>? _otherZoneMarkers;
    [Notify] private bool _showOtherZones = true;
    [Notify] private string _countText = string.Empty;
    [Notify] private bool _canUndo;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ZoneEditorViewModel" /> class.
    /// </summary>
    /// <param name="authoring">Whether the author paints the LEDs the zone starts with, rather than a user picking their own.</param>
    public ZoneEditorViewModel(ConfigurationZoneItem zone, ProfileConfiguration configuration, IEnumerable<ArtemisDevice> devices, bool authoring, Action done)
    {
        Zone = zone;
        _authoring = authoring;
        _configuration = configuration;
        _devices = devices.ToList();
        Color = ZoneColors.Get(configuration, zone);
        ColorBrush = new ImmutableSolidColorBrush(Color);

        Headers = new ObservableCollection<ZoneDeviceHeaderViewModel>(_devices.Select(d => new ZoneDeviceHeaderViewModel(d, () => ToggleWholeDevice(d))));
        OtherZones = configuration.ConfigurationZoneItems
            .Where(z => z != zone)
            .Select(z => new ZoneLegendViewModel(z.Name, new ImmutableSolidColorBrush(ZoneColors.Get(configuration, z))))
            .ToList();
        Shortcuts = ShortcutSections
            .Select(s => (s.Name, Leds: new KeyboardSectionAdaptionHint {Section = s.Section}.GetLeds(_devices).ToList()))
            .Where(s => s.Leds.Count > 0)
            .Select(s => new ZoneShortcutViewModel(s.Name, ReactiveCommand.Create(() => ApplyShortcut(s.Leds))))
            .ToList();

        SelectAll = ReactiveCommand.Create(() => Apply(_devices.SelectMany(d => d.Leds).ToHashSet()));
        Clear = ReactiveCommand.Create(() => Apply([]));
        Invert = ReactiveCommand.Create(() => Apply(_devices.SelectMany(d => d.Leds).Where(l => !_zoneLeds.Contains(l)).ToHashSet()));
        BackToDefault = ReactiveCommand.Create(ExecuteBackToDefault);
        Undo = ReactiveCommand.Create(ExecuteUndo, this.WhenAnyValue(vm => vm.CanUndo));
        Done = ReactiveCommand.Create(done);

        // Other changes to the settings, a reset for example, change what the zone covers too
        _subscription = Observable.FromEventPattern(h => configuration.ConfigurationChanged += h, h => configuration.ConfigurationChanged -= h)
            .Subscribe(_ => Refresh());
        this.WhenAnyValue(vm => vm.ShowOtherZones).Subscribe(_ => Refresh());
        Refresh();
    }

    public ConfigurationZoneItem Zone { get; }
    public Color Color { get; }
    public ObservableCollection<ZoneDeviceHeaderViewModel> Headers { get; }
    public IBrush ColorBrush { get; }
    public List<ZoneLegendViewModel> OtherZones { get; }
    public List<ZoneShortcutViewModel> Shortcuts { get; }
    public ReactiveCommand<Unit, Unit> SelectAll { get; }
    public ReactiveCommand<Unit, Unit> Clear { get; }
    public ReactiveCommand<Unit, Unit> Invert { get; }

    /// <summary>
    ///     Gets the command that puts the zone back on the LEDs the author picked, only offered to users.
    /// </summary>
    public ReactiveCommand<Unit, Unit> BackToDefault { get; }

    /// <summary>
    ///     Gets a value indicating whether a user picks the LEDs, rather than the author painting the defaults.
    /// </summary>
    public bool IsUser => !_authoring;
    public ReactiveCommand<Unit, Unit> Undo { get; }
    public ReactiveCommand<Unit, Unit> Done { get; }

    /// <summary>
    ///     Adds the LED to the zone, or removes it when the zone has it.
    /// </summary>
    public void Toggle(ArtemisLed led)
    {
        HashSet<ArtemisLed> next = _zoneLeds.ToHashSet();
        if (!next.Remove(led))
            next.Add(led);
        Apply(next);
    }

    /// <summary>
    ///     Shows on the preview what selecting the LEDs would do, without changing the zone yet.
    /// </summary>
    public void PreviewChange(IReadOnlyCollection<ArtemisLed> leds, ZoneSelectionMode mode)
    {
        SelectedLeds = Change(leds, mode);
    }

    /// <summary>
    ///     Makes the LEDs the zone, or adds them to it or removes them from it.
    /// </summary>
    public void CommitChange(IReadOnlyCollection<ArtemisLed> leds, ZoneSelectionMode mode)
    {
        Apply(Change(leds, mode));
    }

    /// <summary>
    ///     Drops a change shown by <see cref="PreviewChange" />.
    /// </summary>
    public void CancelChange()
    {
        SelectedLeds = _zoneLeds;
    }

    /// <summary>
    ///     Gets the LED of the provided devices at the provided point on the surface, the smallest one when LEDs overlap.
    /// </summary>
    public ArtemisLed? GetLedAt(double x, double y)
    {
        return GetLedsIn(x, y, x, y).MinBy(l => l.RgbLed.AbsoluteBoundary.Size.Width * l.RgbLed.AbsoluteBoundary.Size.Height);
    }

    /// <summary>
    ///     Gets the LEDs of the provided devices that touch the provided rectangle on the surface.
    /// </summary>
    public List<ArtemisLed> GetLedsIn(double left, double top, double right, double bottom)
    {
        return _devices.SelectMany(d => d.Leds)
            .Where(l =>
            {
                RGB.NET.Core.Rectangle b = l.RgbLed.AbsoluteBoundary;
                return b.Location.X <= right && b.Location.X + b.Size.Width >= left && b.Location.Y <= bottom && b.Location.Y + b.Size.Height >= top;
            })
            .ToList();
    }

    public void Dispose()
    {
        _subscription.Dispose();
    }

    private HashSet<ArtemisLed> Change(IReadOnlyCollection<ArtemisLed> leds, ZoneSelectionMode mode)
    {
        if (mode == ZoneSelectionMode.Replace)
            return leds.ToHashSet();

        HashSet<ArtemisLed> next = _zoneLeds.ToHashSet();
        if (mode == ZoneSelectionMode.Remove)
            next.ExceptWith(leds);
        else
            next.UnionWith(leds);
        return next;
    }

    private void ApplyShortcut(List<ArtemisLed> leds)
    {
        // A shortcut replaces the selection on the devices it has keys on and leaves the other devices alone
        HashSet<ArtemisDevice> devices = leds.Select(l => l.Device).ToHashSet();
        HashSet<ArtemisLed> next = _zoneLeds.Where(l => !devices.Contains(l.Device)).ToHashSet();
        next.UnionWith(leds);
        Apply(next);
    }

    private void ToggleWholeDevice(ArtemisDevice device)
    {
        HashSet<ArtemisLed> next = _zoneLeds.ToHashSet();
        if (device.Leds.All(next.Contains))
            next.ExceptWith(device.Leds);
        else
            next.UnionWith(device.Leds);
        Apply(next);
    }

    private void Apply(HashSet<ArtemisLed> next)
    {
        // Only devices whose LEDs change get picked by a user, the others keep following the rules of the zone
        Dictionary<ArtemisDevice, IReadOnlyCollection<ArtemisLed>> picks = [];
        foreach (ArtemisDevice device in _devices)
        {
            List<ArtemisLed> current = device.Leds.Where(_zoneLeds.Contains).ToList();
            List<ArtemisLed> wanted = device.Leds.Where(next.Contains).ToList();
            if (!current.ToHashSet().SetEquals(wanted))
                picks[device] = wanted;
        }

        if (picks.Count == 0)
        {
            SelectedLeds = _zoneLeds;
            return;
        }

        if (_authoring)
        {
            HashSet<ArtemisLed> previousLeds = _zoneLeds;
            _undo.Push(() => PaintDefault(previousLeds));
            PaintDefault(next);
        }
        else
        {
            ZoneLedSelection? previousValue = Zone.Value?.Copy();
            _undo.Push(() => Zone.Value = previousValue);
            Zone.PickLeds(picks);
        }

        CanUndo = true;
    }

    private void PaintDefault(HashSet<ArtemisLed> leds)
    {
        // The value follows the default while designing, so the preview shows what users start with
        Zone.PickDefaultLeds(leds, _devices);
        Zone.ResetToDefault();
    }

    private void ExecuteBackToDefault()
    {
        if (!Zone.IsChanged)
            return;

        ZoneLedSelection? previousValue = Zone.Value?.Copy();
        _undo.Push(() => Zone.Value = previousValue);
        CanUndo = true;
        Zone.ResetToDefault();
    }

    private void ExecuteUndo()
    {
        if (!_undo.TryPop(out Action? undo))
            return;

        CanUndo = _undo.Count > 0;
        undo();
    }

    private void Refresh()
    {
        Dictionary<Guid, List<ArtemisLed>> zones = _configuration.ResolveZones(_devices);
        _zoneLeds = zones.GetValueOrDefault(Zone.Id)?.ToHashSet() ?? [];
        SelectedLeds = _zoneLeds;

        int total = _devices.Sum(d => d.Leds.Count);
        CountText = $"{_zoneLeds.Count} of {total} LEDs";
        foreach (ZoneDeviceHeaderViewModel header in Headers)
            header.Update(_zoneLeds);

        if (!ShowOtherZones)
        {
            OtherZoneMarkers = null;
            return;
        }

        Dictionary<ArtemisLed, List<Color>> markers = [];
        foreach (ConfigurationZoneItem other in _configuration.ConfigurationZoneItems.Where(z => z != Zone))
        {
            Color color = ZoneColors.Get(_configuration, other);
            foreach (ArtemisLed led in zones.GetValueOrDefault(other.Id) ?? [])
            {
                if (!markers.TryGetValue(led, out List<Color>? colors))
                    markers[led] = colors = [];
                colors.Add(color);
            }
        }

        OtherZoneMarkers = markers.ToDictionary(m => m.Key, IReadOnlyList<Color> (m) => m.Value);
    }
}

/// <summary>
///     The name, LED count and whole-device toggle shown above a device while a zone is edited.
/// </summary>
public partial class ZoneDeviceHeaderViewModel : ViewModelBase
{
    [Notify] private string _countText = string.Empty;
    [Notify] private bool _isWhole;
    [Notify] private double _x;
    [Notify] private double _y;

    public ZoneDeviceHeaderViewModel(ArtemisDevice device, Action toggleWhole)
    {
        Device = device;
        ToggleWhole = ReactiveCommand.Create(toggleWhole);
    }

    public ArtemisDevice Device { get; }
    public string Name => Device.RgbDevice.DeviceInfo.Model;
    public ReactiveCommand<Unit, Unit> ToggleWhole { get; }

    public void Update(IReadOnlySet<ArtemisLed> zoneLeds)
    {
        int count = Device.Leds.Count(zoneLeds.Contains);
        CountText = $"{count} of {Device.Leds.Count}";
        IsWhole = count == Device.Leds.Count;
    }
}

/// <summary>
///     A button that picks a common group of keys, such as WASD.
/// </summary>
public class ZoneShortcutViewModel(string name, ReactiveCommand<Unit, Unit> pick)
{
    public string Name { get; } = name;
    public ReactiveCommand<Unit, Unit> Pick { get; } = pick;

    public override string ToString()
    {
        return Name;
    }
}

/// <summary>
///     The name and color of a zone, shown in the legend of the markers on the preview.
/// </summary>
public record ZoneLegendViewModel(string Name, IBrush Brush);

/// <summary>
///     How LEDs selected with a box combine with the LEDs a zone already has, like selecting on the Windows desktop.
/// </summary>
public enum ZoneSelectionMode
{
    /// <summary>
    ///     The selected LEDs become the zone.
    /// </summary>
    Replace,

    /// <summary>
    ///     The selected LEDs are added to the zone.
    /// </summary>
    Add,

    /// <summary>
    ///     The selected LEDs are taken out of the zone.
    /// </summary>
    Remove
}
