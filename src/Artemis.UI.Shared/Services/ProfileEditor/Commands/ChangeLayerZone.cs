using System;
using System.Collections.Generic;
using Artemis.Core;

namespace Artemis.UI.Shared.Services.ProfileEditor.Commands;

/// <summary>
///     Represents a profile editor command that can be used to change the zone that decides the LEDs of a layer.
/// </summary>
public class ChangeLayerZone : IProfileEditorCommand
{
    private readonly Layer _layer;
    private readonly ConfigurationZoneItem? _zone;
    private readonly List<ArtemisLed> _originalLeds;
    private readonly Guid? _originalZoneId;

    /// <summary>
    ///     Creates a new instance of the <see cref="ChangeLayerZone" /> class.
    /// </summary>
    /// <param name="layer">The layer to change the zone of.</param>
    /// <param name="zone">The zone to assign the layer to, <see langword="null" /> to let the layer keep its current LEDs.</param>
    public ChangeLayerZone(Layer layer, ConfigurationZoneItem? zone)
    {
        _layer = layer;
        _zone = zone;
        _originalLeds = new List<ArtemisLed>(layer.Leds);
        _originalZoneId = layer.ZoneId;
    }

    /// <inheritdoc />
    public string DisplayName => _zone != null ? $"Assign layer to {_zone.Name}" : "Remove layer from zone";

    /// <inheritdoc />
    public void Execute()
    {
        _layer.ZoneId = _zone?.Id;
    }

    /// <inheritdoc />
    public void Undo()
    {
        _layer.ZoneId = _originalZoneId;
        if (_originalZoneId != null)
            return;

        _layer.ClearLeds();
        _layer.AddLeds(_originalLeds);
    }
}
