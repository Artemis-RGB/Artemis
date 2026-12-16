using Artemis.Core;
using Material.Icons;
using RGB.NET.Core;

namespace Artemis.UI.Shared.Utilities;

/// <summary>
///     Describes the state of a device that isn't connected, for badges and tooltips
/// </summary>
/// <param name="Label">A short label for a badge</param>
/// <param name="Description">A sentence explaining what happened and what Artemis does about it, for a tooltip</param>
/// <param name="Icon">An icon for the state</param>
public sealed record DeviceStateDescription(string Label, string Description, MaterialIconKind Icon)
{
    /// <summary>
    ///     Describes the current state of the provided device
    /// </summary>
    /// <returns>The description, or <see langword="null" /> if the device is connected</returns>
    public static DeviceStateDescription? For(ArtemisDevice device)
    {
        return For(device.State, device.StateReason, device.StateException?.Message);
    }

    /// <summary>
    ///     Describes the provided state of a device
    /// </summary>
    /// <param name="state">The state of the device</param>
    /// <param name="reason">Why the state last changed, if known</param>
    /// <param name="error">The message of the error that caused the change, if any</param>
    /// <returns>The description, or <see langword="null" /> for <see cref="ArtemisDeviceState.Connected" /></returns>
    public static DeviceStateDescription? For(ArtemisDeviceState state, ConnectionChangeReason? reason, string? error = null)
    {
        DeviceStateDescription? description = (state, reason) switch
        {
            (ArtemisDeviceState.Connected, _) => null,
            (ArtemisDeviceState.Disconnected, ConnectionChangeReason.WriteFailures) => new DeviceStateDescription("Not responding",
                "Writing to the device failed repeatedly. Artemis keeps trying to reach it.", MaterialIconKind.AlertCircleOutline),
            (ArtemisDeviceState.Disconnected, ConnectionChangeReason.SessionLost) => new DeviceStateDescription("Connection lost",
                "The device provider lost the connection to the software or service of the device. Artemis reconnects when it's back.", MaterialIconKind.LinkVariantOff),
            (ArtemisDeviceState.Disconnected, _) => new DeviceStateDescription("Disconnected",
                "The device was unplugged or switched off. It keeps its place and its LEDs in profiles, and shows the current colors again when it's back.", MaterialIconKind.PowerPlugOff),
            (ArtemisDeviceState.Suspended, _) => new DeviceStateDescription("Released",
                "Artemis handed the device back to its vendor software, for example while the computer is locked or asleep. It takes it back when that's over.", MaterialIconKind.PauseCircleOutline),
            (ArtemisDeviceState.Offline, _) => new DeviceStateDescription("Offline",
                "The device isn't present, its device provider no longer reports it.", MaterialIconKind.CloudOffOutline),
            _ => new DeviceStateDescription(state.ToString(), $"The device is {state.ToString().ToLowerInvariant()}.", MaterialIconKind.HelpCircleOutline)
        };

        if (description != null && !string.IsNullOrWhiteSpace(error))
            description = description with {Description = $"{description.Description}\n\nError: {error}"};
        return description;
    }
}
