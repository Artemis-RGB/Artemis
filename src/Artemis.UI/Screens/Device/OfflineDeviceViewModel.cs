using System.Reactive;
using Artemis.Core;
using Artemis.UI.Shared;
using Humanizer;
using ReactiveUI;
using RGB.NET.Core;

namespace Artemis.UI.Screens.Device;

/// <summary>
///     A device Artemis has settings for that isn't present
/// </summary>
public class OfflineDeviceViewModel : ViewModelBase
{
    public OfflineDeviceViewModel(ArtemisOfflineDevice device, string? pluginName, ReactiveCommand<OfflineDeviceViewModel, Unit> forget)
    {
        Device = device;
        Forget = forget;

        // Legacy devices only have their old identifier, made of the name, manufacturer, model and type
        Name = device.Name ?? device.Identifier;
        Details = device.IsLegacy
            ? "Settings from an earlier version of Artemis, the device hasn't been seen since"
            : $"{device.Manufacturer} {device.Model}".Trim();
        Type = device.DeviceType == RGBDeviceType.Unknown ? null : device.DeviceType.ToString().Humanize();
        PluginName = pluginName ?? "a plugin that isn't installed";
        LastSeen = device.LastSeen != null ? $"Last seen {device.LastSeen.Value.ToLocalTime().Humanize()}" : null;
    }

    public ArtemisOfflineDevice Device { get; }
    public ReactiveCommand<OfflineDeviceViewModel, Unit> Forget { get; }

    public string Name { get; }
    public string Details { get; }
    public string? Type { get; }
    public string PluginName { get; }
    public string? LastSeen { get; }
}
