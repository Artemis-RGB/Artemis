namespace Artemis.Core;

/// <summary>
///     Represents whether a device can currently be written to
/// </summary>
public enum ArtemisDeviceState
{
    /// <summary>
    ///     The device is connected and shows what Artemis renders, if it's enabled
    /// </summary>
    Connected,

    /// <summary>
    ///     The device went away or stopped accepting colors. It keeps its place on the surface and in profiles and shows
    ///     the current frame again when it comes back
    /// </summary>
    Disconnected,

    /// <summary>
    ///     Artemis released control of the device, for example while the computer sleeps or is locked
    /// </summary>
    Suspended,

    /// <summary>
    ///     The device is gone for good, for example because its device provider stopped
    /// </summary>
    Offline
}
