using System.Collections.Generic;

namespace Artemis.Storage.Entities.Profile.AdaptionHints;

public class LedsAdaptionHintEntity : IAdaptionHintEntity
{
    public int DeviceType { get; set; }
    public List<int> LedIds { get; set; } = [];
}
