using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using RGB.NET.Core;

namespace Artemis.Core.Tests.Infrastructure.Services;

/// <summary>
///     A test device provider that records when Artemis releases and takes back the control over its devices, like
///     providers that need to tell their vendor software
/// </summary>
public class ControlTestDeviceProvider : TestDeviceProvider
{
    /// <summary>
    ///     Gets the connection states of the provider's devices each time <see cref="OnControlReleasedAsync" /> was called
    /// </summary>
    public List<DeviceConnectionState[]> Released { get; } = [];

    /// <summary>
    ///     Gets the connection states of the provider's devices each time <see cref="OnControlResumingAsync" /> was called
    /// </summary>
    public List<DeviceConnectionState[]> Resuming { get; } = [];

    /// <summary>
    ///     Gets or sets a boolean indicating whether <see cref="OnControlReleasedAsync" /> throws
    /// </summary>
    public bool FailRelease { get; set; }

    public override Task OnControlReleasedAsync()
    {
        Released.Add(GetStates());
        if (FailRelease)
            throw new InvalidOperationException("The vendor software didn't answer");
        return Task.CompletedTask;
    }

    public override Task OnControlResumingAsync()
    {
        Resuming.Add(GetStates());
        return Task.CompletedTask;
    }

    private DeviceConnectionState[] GetStates()
    {
        return RgbDeviceProvider?.Devices.Select(d => d.ConnectionState).ToArray() ?? [];
    }
}
