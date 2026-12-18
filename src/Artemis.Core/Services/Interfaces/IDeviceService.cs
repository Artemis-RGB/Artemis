using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Artemis.Core.DeviceProviders;

namespace Artemis.Core.Services;

/// <summary>
///     A service that allows you manage an <see cref="ArtemisDevice" />
///     <para>
///         The service processes all device changes one at a time on a thread of its own and raises its events there.
///         Handlers must return quickly and must not wait for the UI thread, post UI work to it instead.
///     </para>
/// </summary>
public interface IDeviceService : IArtemisService
{
    /// <summary>
    ///     Gets a boolean indicating whether Artemis released the control over the devices, see
    ///     <see cref="ReleaseControlAsync" />
    /// </summary>
    bool IsControlReleased { get; }

    /// <summary>
    ///     Gets a read-only collection containing all enabled devices. The collection is a snapshot that never changes, a
    ///     change to the devices replaces it.
    /// </summary>
    IReadOnlyCollection<ArtemisDevice> EnabledDevices { get; }

    /// <summary>
    ///     Gets a read-only collection containing all registered devices. The collection is a snapshot that never changes, a
    ///     change to the devices replaces it.
    /// </summary>
    IReadOnlyCollection<ArtemisDevice> Devices { get; }

    /// <summary>
    ///     Gets the devices Artemis has settings for that aren't present, including devices stored before RGB.NET 4 that
    ///     haven't been seen since. The list is read when called and doesn't change.
    /// </summary>
    IReadOnlyList<ArtemisOfflineDevice> GetOfflineDevices();

    /// <summary>
    ///     Removes the stored settings of a device that isn't present. If the device shows up again it's a new device.
    /// </summary>
    /// <param name="device">The device to forget, from <see cref="GetOfflineDevices" /></param>
    /// <returns>
    ///     <see langword="true" /> if the settings were removed; <see langword="false" /> if the device is present again or
    ///     its settings are gone already
    /// </returns>
    bool ForgetDevice(ArtemisOfflineDevice device);

    /// <summary>
    ///     Removes a disconnected device and its stored settings right away, instead of keeping them for the case the device
    ///     comes back. If it does, it's a new device.
    /// </summary>
    /// <param name="device">The disconnected device to forget</param>
    /// <returns>
    ///     <see langword="true" /> if the device was removed; <see langword="false" /> if it isn't disconnected or no longer
    ///     part of <see cref="Devices" />
    /// </returns>
    bool ForgetDevice(ArtemisDevice device);

    /// <summary>
    ///     Identifies the device by making it blink white 5 times
    /// </summary>
    /// <param name="device"></param>
    void IdentifyDevice(ArtemisDevice device);

    /// <summary>
    ///     Asks device providers to look for devices again, for example after a device was switched on that its provider
    ///     doesn't notice by itself. Returns right away, devices that are found or gone are reported by the usual events.
    ///     Providers that can't reach their devices at the moment ignore the request.
    /// </summary>
    /// <param name="deviceProvider">The device provider to rescan, or <see langword="null" /> to rescan all of them</param>
    void RequestRescan(DeviceProvider? deviceProvider = null);

    /// <summary>
    ///     Applies auto-arranging logic to the surface
    /// </summary>
    /// <param name="leftHanded"></param>
    void AutoArrangeDevices(bool leftHanded);

    /// <summary>
    ///     Apples the best available to the provided <see cref="ArtemisDevice" />
    /// </summary>
    /// <param name="device"></param>
    void LoadDeviceLayout(ArtemisDevice device);

    /// <summary>
    ///     Enables the provided device
    /// </summary>
    /// <param name="device">The device to enable</param>
    void EnableDevice(ArtemisDevice device);

    /// <summary>
    ///     Disables the provided device
    /// </summary>
    /// <param name="device">The device to disable</param>
    void DisableDevice(ArtemisDevice device);

    /// <summary>
    ///     Saves the configuration of the provided device to persistent storage. A device that was removed isn't saved: its
    ///     settings belong to the device that replaced it, or were forgotten.
    /// </summary>
    /// <param name="artemisDevice">The device to save</param>
    void SaveDevice(ArtemisDevice artemisDevice);

    /// <summary>
    ///     Saves the configuration of all current devices to persistent storage
    /// </summary>
    void SaveDevices();

    /// <summary>
    ///     Stops writing the devices of all device providers and hands them back to their vendor software where the provider
    ///     can, like before the system goes to sleep or while the session is locked. Device providers that are enabled while
    ///     the control is released release it too. The devices become <see cref="ArtemisDeviceState.Suspended" />.
    /// </summary>
    Task ReleaseControlAsync();

    /// <summary>
    ///     Takes back the control over the devices after <see cref="ReleaseControlAsync" />. The devices are written
    ///     completely and looked for again, which also covers devices that lost their colors or show up late after the system
    ///     woke up.
    /// </summary>
    Task ResumeControlAsync();

    /// <summary>
    ///     Removes the devices of all device providers and stops the providers at the same time, like when Artemis exits.
    ///     Disabling the device provider features afterwards finds nothing left to stop. Doesn't wait longer than the given
    ///     timeout, providers that take longer keep stopping in the background.
    /// </summary>
    /// <param name="timeout">The longest time to wait for the providers to stop</param>
    Task StopAllAsync(TimeSpan timeout);

    /// <summary>
    ///     Occurs when a single device was added.
    /// </summary>
    event EventHandler<DeviceEventArgs> DeviceAdded;

    /// <summary>
    ///     Occurs when a single device was removed.
    /// </summary>
    event EventHandler<DeviceEventArgs> DeviceRemoved;

    /// <summary>
    ///     Occurs when a single device was disabled
    /// </summary>
    event EventHandler<DeviceEventArgs> DeviceEnabled;

    /// <summary>
    ///     Occurs when a single device was disabled.
    /// </summary>
    event EventHandler<DeviceEventArgs> DeviceDisabled;

    /// <summary>
    ///     Occurs when the <see cref="ArtemisDevice.State" /> of a device changed, for example because it was unplugged. A
    ///     device that disconnects stays in <see cref="Devices" />, it's only removed when its provider removes it.
    /// </summary>
    event EventHandler<DeviceStateEventArgs> DeviceStateChanged;

    /// <summary>
    ///     Occurs when a device provider was added.
    /// </summary>
    event EventHandler<DeviceProviderEventArgs> DeviceProviderAdded;

    /// <summary>
    ///     Occurs when a device provider was removed.
    /// </summary>
    event EventHandler<DeviceProviderEventArgs> DeviceProviderRemoved;

    /// <summary>
    ///     Occurs when the surface has had modifications to its LED collection
    /// </summary>
    event EventHandler LedsChanged;
}