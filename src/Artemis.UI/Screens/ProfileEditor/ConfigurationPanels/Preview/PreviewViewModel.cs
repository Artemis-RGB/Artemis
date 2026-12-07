using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Shared;
using Artemis.UI.Shared.Services.ProfileEditor;
using Avalonia.Media;
using PropertyChanged.SourceGenerator;
using ReactiveUI;

namespace Artemis.UI.Screens.ProfileEditor.ConfigurationPanels.Preview;

public partial class PreviewViewModel : ActivatableViewModelBase
{
    private ObservableAsPropertyHelper<ProfileConfiguration?>? _profileConfiguration;
    private ConfigurationZoneItem? _highlightedZone;
    private IDisposable? _zoneEditorSubscription;
    [Notify] private IReadOnlySet<ArtemisLed>? _highlightedLeds;
    [Notify] private Color _highlightColor = Color.Parse("#01D4B9");
    [Notify] private ZoneEditorViewModel? _zoneEditor;

    public PreviewViewModel(IProfileEditorService profileEditorService, IDeviceService deviceService)
    {
        Devices = new ObservableCollection<ArtemisDevice>(deviceService.EnabledDevices.OrderBy(d => d.ZIndex));

        this.WhenActivated(d =>
        {
            _profileConfiguration = profileEditorService.ProfileConfiguration.ToProperty(this, vm => vm.ProfileConfiguration).DisposeWith(d);

            // Rules and picked devices change what the highlighted zone covers
            profileEditorService.ProfileConfiguration
                .Select(p => p != null
                    ? Observable.FromEventPattern(h => p.ConfigurationChanged += h, h => p.ConfigurationChanged -= h)
                    : Observable.Empty<System.Reactive.EventPattern<object>>())
                .Switch()
                .Subscribe(_ => UpdateLedHighlights())
                .DisposeWith(d);

            // A zone of another profile can't be edited here
            profileEditorService.ProfileConfiguration.Subscribe(_ => StopEditing()).DisposeWith(d);

            Disposable.Create(StopEditing).DisposeWith(d);
        });
    }

    public ProfileConfiguration? ProfileConfiguration => _profileConfiguration?.Value;
    public ObservableCollection<ArtemisDevice> Devices { get; }

    /// <summary>
    ///     Shows which LEDs the provided zone covers, <see langword="null" /> shows the preview as usual.
    /// </summary>
    public void HighlightZone(ConfigurationZoneItem? zone)
    {
        if (ReferenceEquals(_highlightedZone, zone))
            return;

        _highlightedZone = zone;
        UpdateLedHighlights();
    }

    /// <summary>
    ///     Starts picking the LEDs of the provided zone on the preview, stopping any zone that was being edited.
    /// </summary>
    /// <param name="authoring">Whether the author paints the LEDs the zone starts with, rather than a user picking their own.</param>
    public void StartEditing(ConfigurationZoneItem zone, bool authoring = false)
    {
        ProfileConfiguration? configuration = ProfileConfiguration;
        if (configuration == null || ZoneEditor?.Zone == zone)
            return;

        StopEditing();

        ZoneEditorViewModel editor = new(zone, configuration, Devices, authoring, StopEditing);
        _zoneEditorSubscription = editor.WhenAnyValue(e => e.SelectedLeds).Subscribe(_ => UpdateLedHighlights());
        ZoneEditor = editor;
        UpdateLedHighlights();
    }

    /// <summary>
    ///     Stops picking LEDs, if a zone is being edited.
    /// </summary>
    public void StopEditing()
    {
        if (ZoneEditor == null)
            return;

        _zoneEditorSubscription?.Dispose();
        _zoneEditorSubscription = null;
        ZoneEditor.Dispose();
        ZoneEditor = null;
        UpdateLedHighlights();
    }

    public void RequestAutoFit()
    {
        AutoFitRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? AutoFitRequested;

    private void UpdateLedHighlights()
    {
        // While a zone is edited it stays highlighted, hovering other zones changes nothing
        if (ZoneEditor != null)
        {
            HighlightColor = ZoneEditor.Color;
            HighlightedLeds = ZoneEditor.SelectedLeds;
            return;
        }

        ProfileConfiguration? configuration = ProfileConfiguration;
        if (_highlightedZone == null || configuration == null)
        {
            HighlightedLeds = null;
            return;
        }

        List<ArtemisDevice> devices = Devices.ToList();
        HighlightColor = ZoneColors.Get(configuration, _highlightedZone);
        HighlightedLeds = configuration.ResolveZones(devices).GetValueOrDefault(_highlightedZone.Id)?.ToHashSet() ?? [];
    }
}
