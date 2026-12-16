namespace Artemis.Storage.Entities.Surface;

/// <summary>
///     The kinds of identifiers a <see cref="DeviceEntity" /> can be stored under
/// </summary>
public enum DeviceIdKind
{
    /// <summary>
    ///     The identifier Artemis built from the device's name, manufacturer, model and type before RGB.NET 4
    /// </summary>
    Legacy = 0,

    /// <summary>
    ///     The RGB.NET device id: the provider name and the device's hardware key
    /// </summary>
    DeviceId = 1
}
