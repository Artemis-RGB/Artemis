using System;
using Artemis.Storage.Entities.Surface;
using RGB.NET.Core;

namespace Artemis.Core;

/// <summary>
///     A device Artemis has settings for that isn't present: its device provider isn't running or didn't find it. These
///     aren't <see cref="ArtemisDevice" />s, Artemis only knows what it stored about them.
/// </summary>
public sealed class ArtemisOfflineDevice
{
    internal ArtemisOfflineDevice(DeviceEntity deviceEntity)
    {
        Identifier = deviceEntity.Id;
        IsLegacy = deviceEntity.IdKind == DeviceIdKind.Legacy;
        LegacyIdentifier = deviceEntity.LegacyId;
        Name = deviceEntity.Name;
        Manufacturer = deviceEntity.Manufacturer;
        Model = deviceEntity.Model;
        DeviceType = deviceEntity.DeviceType != null ? (RGBDeviceType) deviceEntity.DeviceType.Value : GetLegacyDeviceType(deviceEntity.Id);
        LastSeen = deviceEntity.LastSeen;
        IsEnabled = deviceEntity.IsEnabled;
        PluginGuid = Guid.TryParse(deviceEntity.DeviceProvider, out Guid pluginGuid) ? pluginGuid : null;
    }

    /// <summary>
    ///     Gets the identifier the device is stored under, see <see cref="ArtemisDevice.Identifier" />
    /// </summary>
    public string Identifier { get; }

    /// <summary>
    ///     Gets whether the device is stored under the identifier Artemis used before RGB.NET 4 and hasn't been seen since.
    ///     Such devices have no <see cref="Name" />, <see cref="Manufacturer" />, <see cref="Model" /> or
    ///     <see cref="LastSeen" />; the <see cref="Identifier" /> is made of the name, manufacturer, model and type.
    /// </summary>
    public bool IsLegacy { get; }

    /// <summary>
    ///     Gets the identifier the device was stored under before RGB.NET 4, if it was
    /// </summary>
    public string? LegacyIdentifier { get; }

    /// <summary>
    ///     Gets the name of the device when it was last seen, or <see langword="null" /> for legacy devices
    /// </summary>
    public string? Name { get; }

    /// <summary>
    ///     Gets the manufacturer of the device when it was last seen, or <see langword="null" /> for legacy devices
    /// </summary>
    public string? Manufacturer { get; }

    /// <summary>
    ///     Gets the model of the device when it was last seen, or <see langword="null" /> for legacy devices
    /// </summary>
    public string? Model { get; }

    /// <summary>
    ///     Gets the type of the device, <see cref="RGBDeviceType.Unknown" /> if it isn't known
    /// </summary>
    public RGBDeviceType DeviceType { get; }

    /// <summary>
    ///     Gets when the device was last seen, or <see langword="null" /> for legacy devices
    /// </summary>
    public DateTimeOffset? LastSeen { get; }

    /// <summary>
    ///     Gets whether the device was enabled
    /// </summary>
    public bool IsEnabled { get; }

    /// <summary>
    ///     Gets the GUID of the plugin whose device provider found the device
    /// </summary>
    public Guid? PluginGuid { get; }

    // Legacy identifiers end with the device type
    private static RGBDeviceType GetLegacyDeviceType(string identifier)
    {
        int separator = identifier.LastIndexOf('-');
        return separator >= 0 && Enum.TryParse(identifier.AsSpan(separator + 1), false, out RGBDeviceType deviceType) ? deviceType : RGBDeviceType.Unknown;
    }
}
