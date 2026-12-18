using System.Diagnostics;
using Artemis.Core.DeviceProviders;
using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     When Artemis exits all device providers are stopped at the same time, before the plugins are disabled one by one
/// </summary>
public class DeviceShutdownTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();

    [Fact]
    public async Task StopAll_RemovesAllDevicesAndStopsEveryProvider()
    {
        TestDeviceProvider first = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ControlTestDeviceProvider second = AddDeviceProvider(new ControlTestDeviceProvider(), TestLayouts.SmallLedStrip);
        List<ArtemisDevice> devices = Devices.Devices.ToList();
        List<ArtemisDevice> removed = [];
        List<DeviceProvider> providersRemoved = [];
        Devices.DeviceRemoved += (_, e) => removed.Add(e.Device);
        Devices.DeviceProviderRemoved += (_, e) => providersRemoved.Add(e.DeviceProvider);

        await Devices.StopAllAsync(Timeout);

        Devices.Devices.ShouldBeEmpty();
        Devices.EnabledDevices.ShouldBeEmpty();
        removed.ShouldBe(devices, ignoreOrder: true);
        devices.ShouldAllBe(d => d.State == ArtemisDeviceState.Offline);
        providersRemoved.ShouldBe<DeviceProvider>([first, second], ignoreOrder: true);
        first.LastRgbDeviceProvider!.State.ShouldBe(ProviderState.Stopped);
        second.LastRgbDeviceProvider!.State.ShouldBe(ProviderState.Stopped);
        Resolve<IRenderService>().Surface.Devices.ShouldBeEmpty();
    }

    [Fact]
    public async Task StopAll_StopsTheProvidersAtTheSameTime()
    {
        Enable(new EnumeratingDeviceProvider {StopDelay = TimeSpan.FromSeconds(1)});
        Enable(new SecondEnumeratingDeviceProvider {StopDelay = TimeSpan.FromSeconds(1)});
        Enable(new ThirdEnumeratingDeviceProvider {StopDelay = TimeSpan.FromSeconds(1)});

        Stopwatch stopwatch = Stopwatch.StartNew();
        await Devices.StopAllAsync(Timeout);

        // One after another would take 3 seconds
        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task StopAll_WaitsNoLongerThanTheTimeout()
    {
        EnumeratingDeviceProvider slow = Enable(new EnumeratingDeviceProvider {StopDelay = TimeSpan.FromSeconds(3)});

        Stopwatch stopwatch = Stopwatch.StartNew();
        await Devices.StopAllAsync(TimeSpan.FromMilliseconds(300));

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(1.5));
        Devices.Devices.ShouldBeEmpty();
        // It keeps stopping in the background
        Wait.Until(() => slow.RgbDeviceProvider!.State == ProviderState.Stopped, Timeout).ShouldBeTrue();
    }

    [Fact]
    public async Task DisablingTheProvidersAfterwards_FindsNothingLeft()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        await Devices.StopAllAsync(Timeout);
        int providersRemoved = 0;
        Devices.DeviceProviderRemoved += (_, _) => providersRemoved++;

        DisableFeature(provider);

        provider.IsEnabled.ShouldBeFalse();
        provider.RgbDeviceProvider.ShouldBeNull();
        providersRemoved.ShouldBe(0);
    }

    [Fact]
    public async Task StopAll_WithoutProviders_DoesNothing()
    {
        await Should.NotThrowAsync(() => Devices.StopAllAsync(Timeout));
    }

    private T Enable<T>(T provider) where T : EnumeratingDeviceProvider
    {
        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));
        EnableFeature(provider);
        WaitForDeviceService();
        return provider;
    }

    // Features of the same type share their ID, which the device service tells providers apart by
    private class SecondEnumeratingDeviceProvider : EnumeratingDeviceProvider;

    private class ThirdEnumeratingDeviceProvider : EnumeratingDeviceProvider;
}
