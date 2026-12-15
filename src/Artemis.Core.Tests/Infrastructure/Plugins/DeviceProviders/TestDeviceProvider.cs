using Artemis.Core.DeviceProviders;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;

/// <summary>
///     A device provider feature that provides devices simulated from layout files by RGB.NET's debug provider. The devices
///     go through the same update path as real devices, only the write to the hardware is left out.
/// </summary>
public class TestDeviceProvider : DeviceProvider
{
    private static readonly TimeSpan DeviceTimeout = TimeSpan.FromSeconds(10);
    private static int _instances;

    private readonly List<DeviceLayout> _layouts = [];
    private DebugDeviceProvider? _rgbDeviceProvider;

    public TestDeviceProvider()
    {
        // Device IDs contain the name of their provider, a surface only accepts one provider of each name
        Name = $"Test {Interlocked.Increment(ref _instances)}";
    }

    /// <summary>
    ///     Gets the name of the RGB.NET provider
    /// </summary>
    public string Name { get; }

    public override IRGBDeviceProvider RgbDeviceProvider => GetRgbDeviceProvider();

    /// <summary>
    ///     Adds a device simulated from the provided layout. It shows up when the provider is started, or right away if it
    ///     already runs.
    /// </summary>
    /// <returns>The ID the device gets</returns>
    public DeviceId AddDevice(DeviceLayout layout)
    {
        DebugDeviceProvider provider = GetRgbDeviceProvider();
        _layouts.Add(layout);
        return provider.SimulateArrive(layout, GetHardwareKey(_layouts.Count - 1));
    }

    /// <summary>
    ///     Adds a device simulated from the provided layout, starts the provider if needed and waits for the device.
    /// </summary>
    public IRGBDevice CreateDevice(DeviceLayout layout)
    {
        DeviceId id = AddDevice(layout);
        DebugDeviceProvider provider = GetRgbDeviceProvider();
        if (provider.State == ProviderState.Stopped)
            provider.StartAsync().GetAwaiter().GetResult();

        return Wait.Until(() => provider.Devices.FirstOrDefault(d => d.Id == id), DeviceTimeout)
               ?? throw new TimeoutException($"The device {id} did not show up within {DeviceTimeout}");
    }

    public override void Enable()
    {
    }

    public override void Disable()
    {
        // Like device provider plugins do, the next enable gets a new RGB.NET provider with the same devices
        _rgbDeviceProvider?.Dispose();
        _rgbDeviceProvider = null;
    }

    private DebugDeviceProvider GetRgbDeviceProvider()
    {
        if (_rgbDeviceProvider != null)
            return _rgbDeviceProvider;

        _rgbDeviceProvider = new DebugDeviceProvider(new DebugDeviceProviderOptions {Name = Name});
        for (int i = 0; i < _layouts.Count; i++)
            _rgbDeviceProvider.SimulateArrive(_layouts[i], GetHardwareKey(i));

        return _rgbDeviceProvider;
    }

    private static string GetHardwareKey(int index)
    {
        return $"Device {index}";
    }
}
