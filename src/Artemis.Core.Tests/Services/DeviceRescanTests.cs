using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     A rescan asks device providers to look for devices again, it finds devices a provider isn't told about by itself
/// </summary>
public class DeviceRescanTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();

    [Fact]
    public void RequestRescan_FindsADeviceItsProviderWasNotToldAbout()
    {
        EnumeratingDeviceProvider provider = Enable(new EnumeratingDeviceProvider(), TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.ShouldHaveSingleItem();
        IRGBDevice rgbKeyboard = keyboard.RgbDevice;
        List<ArtemisDevice> added = [];
        Devices.DeviceAdded += (_, e) => added.Add(e.Device);
        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));

        // Without a rescan the provider doesn't know
        Thread.Sleep(200);
        WaitForDeviceService();
        Devices.Devices.Count.ShouldBe(1);

        Devices.RequestRescan(provider);

        Wait.Until(() => Devices.Devices.Count == 2, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        ArtemisDevice strip = added.ShouldHaveSingleItem();
        strip.DeviceType.ShouldBe(RGBDeviceType.LedStripe);
        strip.RgbDevice.Surface.ShouldNotBeNull();
        // The device it knew already stays as it is
        Devices.Devices.ShouldContain(keyboard);
        keyboard.RgbDevice.ShouldBeSameAs(rgbKeyboard);
    }

    [Fact]
    public void RequestRescan_WithoutAProvider_RescansAllOfThem()
    {
        EnumeratingDeviceProvider first = Enable(new EnumeratingDeviceProvider());
        SecondEnumeratingDeviceProvider second = Enable(new SecondEnumeratingDeviceProvider());
        first.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.KeyboardAnsi));
        second.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));

        Devices.RequestRescan();

        Wait.Until(() => Devices.Devices.Count == 2, Timeout).ShouldBeTrue();
        Devices.Devices.Select(d => d.DeviceProvider).ShouldBe([first, second], ignoreOrder: true);
    }

    [Fact]
    public void RequestRescan_OfOneProvider_LeavesTheOthersAlone()
    {
        EnumeratingDeviceProvider first = Enable(new EnumeratingDeviceProvider());
        SecondEnumeratingDeviceProvider second = Enable(new SecondEnumeratingDeviceProvider());
        first.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.KeyboardAnsi));
        second.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));
        int secondEnumerations = second.Enumerations;

        Devices.RequestRescan(first);

        Wait.Until(() => Devices.Devices.Count == 1, Timeout).ShouldBeTrue();
        Thread.Sleep(200);
        WaitForDeviceService();
        Devices.Devices.ShouldHaveSingleItem().DeviceProvider.ShouldBe(first);
        second.Enumerations.ShouldBe(secondEnumerations);
    }

    [Fact]
    public void RequestRescan_OfADisabledProvider_DoesNothing()
    {
        EnumeratingDeviceProvider provider = Enable(new EnumeratingDeviceProvider());
        DisableFeature(provider);
        int enumerations = provider.Enumerations;

        Devices.RequestRescan(provider);
        WaitForDeviceService();

        provider.Enumerations.ShouldBe(enumerations);
        Devices.Devices.ShouldBeEmpty();
    }

    private T Enable<T>(T provider, params string[] layoutPaths) where T : EnumeratingDeviceProvider
    {
        foreach (string layoutPath in layoutPaths)
            provider.AddDevice(DeviceLayoutSerializer.Load(layoutPath));
        EnableFeature(provider);
        WaitForDeviceService();
        return provider;
    }

    // Features of the same type share their ID, which the device service tells providers apart by
    private class SecondEnumeratingDeviceProvider : EnumeratingDeviceProvider;
}
