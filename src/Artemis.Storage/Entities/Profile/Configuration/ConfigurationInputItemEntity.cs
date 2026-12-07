using System;
using System.Collections.Generic;
using Artemis.Storage.Entities.Profile.AdaptionHints;

namespace Artemis.Storage.Entities.Profile.Configuration;

public abstract class ConfigurationInputItemEntity : IConfigurationItemEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    ///     The JSON-serialized default value as set by the author of the profile
    /// </summary>
    public string? DefaultValue { get; set; }

    public List<ConfigurationDropdownValueEntity> DropdownValues { get; set; } = [];

    /// <summary>
    ///     The ID of the item this item depends on, if any
    /// </summary>
    public Guid? DependsOnId { get; set; }

    /// <summary>
    ///     The JSON-serialized value the item this item depends on must have for this item to apply
    /// </summary>
    public string? DependsOnValue { get; set; }
}

public class ConfigurationDropdownValueEntity
{
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    ///     The JSON-serialized value of the dropdown option
    /// </summary>
    public string? Value { get; set; }
}

public class ConfigurationStringItemEntity : ConfigurationInputItemEntity;

public class ConfigurationSKColorItemEntity : ConfigurationInputItemEntity;

public class ConfigurationColorGradientItemEntity : ConfigurationInputItemEntity;

public class ConfigurationZoneItemEntity : ConfigurationInputItemEntity
{
    public List<IAdaptionHintEntity> Rules { get; set; } = [];
    public bool IncludeRemainingLeds { get; set; }
    public int? ColorIndex { get; set; }
}

public class ConfigurationBooleanItemEntity : ConfigurationInputItemEntity
{
    public string TrueText { get; set; } = string.Empty;
    public string FalseText { get; set; } = string.Empty;
}

public class ConfigurationNumericItemEntity : ConfigurationInputItemEntity
{
    public float? Minimum { get; set; }
    public float? Maximum { get; set; }
    public bool Slider { get; set; }
    public float? Step { get; set; }
    public string? Unit { get; set; }
}
