using System.Collections.Generic;
using System.Linq;

namespace Artemis.Core;

/// <summary>
///     Represents the LEDs picked for a zone, per device.
/// </summary>
/// <remarks>
///     A device without an entry follows the rules of the zone, an entry without LEDs leaves the device out.
/// </remarks>
public sealed class ZoneLedSelection
{
    /// <summary>
    ///     Gets or sets the names of the picked LEDs by the identifier of their device.
    /// </summary>
    public Dictionary<string, List<string>> Devices { get; set; } = [];

    /// <summary>
    ///     Creates a deep copy of the selection.
    /// </summary>
    public ZoneLedSelection Copy()
    {
        return new ZoneLedSelection {Devices = Devices.ToDictionary(d => d.Key, d => d.Value.ToList())};
    }

    /// <summary>
    ///     Determines whether this selection picks the same LEDs on the same devices as the provided selection.
    /// </summary>
    public bool IsSameAs(ZoneLedSelection other)
    {
        if (Devices.Count != other.Devices.Count)
            return false;

        foreach ((string device, List<string> leds) in Devices)
        {
            if (!other.Devices.TryGetValue(device, out List<string>? otherLeds) || !leds.ToHashSet().SetEquals(otherLeds))
                return false;
        }

        return true;
    }
}
