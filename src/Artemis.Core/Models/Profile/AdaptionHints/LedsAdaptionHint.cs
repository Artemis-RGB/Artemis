using System.Collections.Generic;
using System.Linq;
using Artemis.Storage.Entities.Profile.AdaptionHints;
using RGB.NET.Core;

namespace Artemis.Core;

/// <summary>
///     Represents a hint that adapts layers to the LEDs with certain IDs on every device of a type.
/// </summary>
public class LedsAdaptionHint : CorePropertyChanged, IAdaptionHint
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="LedsAdaptionHint" /> class.
    /// </summary>
    public LedsAdaptionHint()
    {
    }

    internal LedsAdaptionHint(LedsAdaptionHintEntity entity)
    {
        DeviceType = (RGBDeviceType) entity.DeviceType;
        LedIds = entity.LedIds.Select(id => (LedId) id).ToList();
    }

    /// <summary>
    ///     Gets or sets the type of devices to take the LEDs from.
    /// </summary>
    public RGBDeviceType DeviceType
    {
        get;
        set => SetAndNotify(ref field, value);
    }

    /// <summary>
    ///     Gets or sets the IDs of the LEDs to take.
    /// </summary>
    public IReadOnlyList<LedId> LedIds
    {
        get;
        set => SetAndNotify(ref field, value);
    } = [];

    /// <inheritdoc />
    public void Apply(Layer layer, List<ArtemisDevice> devices)
    {
        layer.AddLeds(GetLeds(devices));
    }

    /// <inheritdoc />
    public IEnumerable<ArtemisLed> GetLeds(List<ArtemisDevice> devices)
    {
        HashSet<LedId> ledIds = LedIds.ToHashSet();
        return devices
            .Where(d => DeviceType == RGBDeviceType.All || d.DeviceType == DeviceType)
            .SelectMany(d => d.Leds.Where(l => ledIds.Contains(l.RgbLed.Id)))
            .ToList();
    }

    /// <inheritdoc />
    public IAdaptionHintEntity GetEntry()
    {
        return new LedsAdaptionHintEntity {DeviceType = (int) DeviceType, LedIds = LedIds.Select(id => (int) id).ToList()};
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"LEDs adaption - {nameof(DeviceType)}: {DeviceType}, {nameof(LedIds)}: {LedIds.Count}";
    }
}
