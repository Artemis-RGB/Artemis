using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Items;

public partial class ConfigurationZoneItemViewModel : ConfigurationInputItemViewModel<ConfigurationZoneItem, ZoneLedSelection>
{
    private readonly ProfileConfiguration _profileConfiguration;
    private readonly IDeviceService _deviceService;
    private readonly PreviewViewModel? _preview;
    [Notify] private string _summary = string.Empty;
    [Notify] private bool _isNotOnSetup;
    [Notify] private string _editTip = string.Empty;
    [Notify] private bool _isEditing;
    [Notify] private IBrush _colorBrush = Brushes.Transparent;

    public ConfigurationZoneItemViewModel(ConfigurationZoneItem item, ProfileConfiguration profileConfiguration, IDeviceService deviceService, PreviewViewModel? preview) : base(item)
    {
        _profileConfiguration = profileConfiguration;
        _deviceService = deviceService;
        _preview = preview;

        // Also enabled without a preview, so the designer shows the button the way users see it
        Edit = ReactiveCommand.Create(() => _preview?.StartEditing(Item));
        Done = ReactiveCommand.Create(() => _preview?.StopEditing());

        this.WhenActivated(d =>
        {
            // Rules are edited while designing, and other zones taking the remaining LEDs change what this zone gets
            Observable.FromEventPattern(h => _profileConfiguration.ConfigurationChanged += h, h => _profileConfiguration.ConfigurationChanged -= h)
                .Subscribe(_ => Refresh())
                .DisposeWith(d);

            if (_preview != null)
                _preview.WhenAnyValue(p => p.ZoneEditor).Subscribe(e => IsEditing = e?.Zone == Item).DisposeWith(d);

            Refresh();
        });
    }

    public ReactiveCommand<Unit, Unit> Edit { get; }
    public ReactiveCommand<Unit, Unit> Done { get; }

    /// <summary>
    ///     Sets whether the pointer is over the zone, the preview shows its LEDs meanwhile.
    /// </summary>
    public void SetHovered(bool isHovered)
    {
        _preview?.HighlightZone(isHovered ? Item : null);
    }

    /// <inheritdoc />
    protected override void OnValueChanged()
    {
        Refresh();
    }

    private void Refresh()
    {
        ColorBrush = new ImmutableSolidColorBrush(ZoneColors.Get(_profileConfiguration, Item));

        List<ArtemisDevice> devices = _deviceService.EnabledDevices.ToList();
        List<ArtemisLed> leds = _profileConfiguration.ResolveZones(devices).GetValueOrDefault(Item.Id) ?? [];
        int deviceCount = leds.Select(l => l.Device).Distinct().Count();
        int total = devices.Sum(d => d.Leds.Count);

        // Covering nothing while the user picked nothing means the setup has none of the devices the zone is meant for
        IsNotOnSetup = leds.Count == 0 && !devices.Any(Item.IsPicked);
        EditTip = IsNotOnSetup
            ? "None of your devices are what this setting is meant for. Choose LEDs to use it anyway."
            : "Choose which LEDs this applies to";
        if (IsNotOnSetup)
            Summary = "Not on your setup";
        else if (leds.Count == 0)
            Summary = "No LEDs";
        else if (leds.Count == total)
            Summary = devices.Count == 1 ? "The whole device" : $"All {devices.Count} devices";
        else
            Summary = deviceCount == 1 ? $"{leds.Count} LEDs on 1 device" : $"{leds.Count} LEDs on {deviceCount} devices";
    }
}
