using System;
using RGB.NET.Core;

namespace Artemis.Core;

/// <summary>
///     Provides data about a change of a device's <see cref="ArtemisDevice.State" />
/// </summary>
public class DeviceStateEventArgs : DeviceEventArgs
{
    internal DeviceStateEventArgs(ArtemisDevice device, ArtemisDeviceState oldState, ArtemisDeviceState newState, ConnectionChangeReason reason, Exception? exception)
        : base(device)
    {
        OldState = oldState;
        NewState = newState;
        Reason = reason;
        Exception = exception;
    }

    /// <summary>
    ///     Gets the state the device was in before
    /// </summary>
    public ArtemisDeviceState OldState { get; }

    /// <summary>
    ///     Gets the state the device is in now
    /// </summary>
    public ArtemisDeviceState NewState { get; }

    /// <summary>
    ///     Gets the reason the state changed
    /// </summary>
    public ConnectionChangeReason Reason { get; }

    /// <summary>
    ///     Gets the exception that caused the change, if any, for example the last failed write
    /// </summary>
    public Exception? Exception { get; }
}
