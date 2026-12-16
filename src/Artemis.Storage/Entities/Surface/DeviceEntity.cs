using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Artemis.Storage.Entities.Surface;

public class DeviceEntity
{
    public DeviceEntity()
    {
        InputIdentifiers = [];
        InputMappings = [];
        Categories = [];
    }

    [MaxLength(512)]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    ///     What kind of identifier <see cref="Id" /> is
    /// </summary>
    public DeviceIdKind IdKind { get; set; }

    /// <summary>
    ///     The identifier the device was stored under before it got its RGB.NET device id, if it had one
    /// </summary>
    [MaxLength(512)]
    public string? LegacyId { get; set; }

    [MaxLength(512)]
    public string DeviceProvider { get; set; } = string.Empty;

    public float X { get; set; }
    public float Y { get; set; }
    public float Rotation { get; set; }
    public float Scale { get; set; }
    public int ZIndex { get; set; }
    public float RedScale { get; set; }
    public float GreenScale { get; set; }
    public float BlueScale { get; set; }
    public bool IsEnabled { get; set; }

    public int PhysicalLayout { get; set; }

    [MaxLength(32)]
    public string? LogicalLayout { get; set; }

    [MaxLength(64)]
    public string? LayoutType { get; set; }

    [MaxLength(512)]
    public string? LayoutParameter { get; set; }

    /// <summary>
    ///     The name of the device when it was last seen, so it can be shown while it's not connected
    /// </summary>
    [MaxLength(512)]
    public string? Name { get; set; }

    /// <summary>
    ///     The manufacturer of the device when it was last seen
    /// </summary>
    [MaxLength(512)]
    public string? Manufacturer { get; set; }

    /// <summary>
    ///     The model of the device when it was last seen
    /// </summary>
    [MaxLength(512)]
    public string? Model { get; set; }

    /// <summary>
    ///     The RGB.NET device type of the device when it was last seen
    /// </summary>
    public int? DeviceType { get; set; }

    /// <summary>
    ///     When the device was last seen
    /// </summary>
    public DateTimeOffset? LastSeen { get; set; }

    public List<DeviceInputIdentifierEntity> InputIdentifiers { get; set; }
    public List<InputMappingEntity> InputMappings { get; set; }
    public List<int> Categories { get; set; }
}

public class InputMappingEntity
{
    public int OriginalLedId { get; set; }
    public int MappedLedId { get; set; }
}

public class DeviceInputIdentifierEntity
{
    public string InputProvider { get; set; } = string.Empty;
    public string Identifier { get; set; } = string.Empty;
}