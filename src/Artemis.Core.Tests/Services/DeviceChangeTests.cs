using System.Diagnostics;
using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Devices that come and go while their provider runs, and how the device service processes such changes: one at a
///     time on a worker of its own, raising its events there
/// </summary>
public class DeviceChangeTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly string Headset = Path.Combine(AppContext.BaseDirectory, "DefaultLayouts", "Artemis", "Headset", "Artemis 4 LEDs headset.xml");

    private IDeviceService Devices => Resolve<IDeviceService>();

    [Fact]
    public void ADeviceArrivingWhileTheProviderRuns_IsAddedOnce()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        List<ArtemisDevice> added = [];
        Devices.DeviceAdded += (_, e) => added.Add(e.Device);

        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));

        Wait.Until(() => Devices.Devices.Count == 2, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        ArtemisDevice strip = added.ShouldHaveSingleItem();
        strip.RgbDevice.DeviceInfo.DeviceType.ShouldBe(RGBDeviceType.LedStripe);
        strip.DeviceProvider.ShouldBeSameAs(provider);
        Devices.EnabledDevices.ShouldContain(strip);
    }

    [Fact]
    public void ADeviceThatDisconnects_IsKeptUntilTheProviderRemovesIt()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        ArtemisDevice keyboard = Devices.Devices.Single(d => d.RgbDevice.DeviceInfo.DeviceType == RGBDeviceType.Keyboard);
        List<ArtemisDevice> removed = [];
        Devices.DeviceRemoved += (_, e) => removed.Add(e.Device);

        provider.LastRgbDeviceProvider!.SimulateDepart(keyboard.RgbDevice.Id);
        Wait.Until(() => keyboard.RgbDevice.ConnectionState == DeviceConnectionState.Disconnected, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        Devices.Devices.ShouldContain(keyboard);
        removed.ShouldBeEmpty();

        provider.LastRgbDeviceProvider.Remove(keyboard.RgbDevice).ShouldBeTrue();
        Wait.Until(() => Devices.Devices.Count == 1, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        Devices.Devices.ShouldNotContain(keyboard);
        Devices.EnabledDevices.ShouldNotContain(keyboard);
        removed.ShouldHaveSingleItem().ShouldBeSameAs(keyboard);
    }

    [Fact]
    public void DeviceLists_AreSnapshotsThatDontChange()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        IReadOnlyCollection<ArtemisDevice> devices = Devices.Devices;
        IReadOnlyCollection<ArtemisDevice> enabledDevices = Devices.EnabledDevices;

        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));
        Wait.Until(() => Devices.Devices.Count == 2, Timeout).ShouldBeTrue();
        WaitForDeviceService();

        devices.ShouldHaveSingleItem();
        enabledDevices.ShouldHaveSingleItem();
        Devices.EnabledDevices.Count.ShouldBe(2);
    }

    [Fact]
    public void DeviceEvents_AreNotRaisedOnRgbNetsThread()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        using ManualResetEventSlim deviceAdded = new();
        int addedThread = -1;
        int rgbNetThread = -1;
        Devices.DeviceAdded += (_, _) =>
        {
            addedThread = Environment.CurrentManagedThreadId;
            deviceAdded.Set();
        };

        // Runs after the device service's handler, on the same RGB.NET thread, and holds that thread until the device was
        // added. Had the device service added it right in its handler, that would have been on this thread
        provider.LastRgbDeviceProvider!.DevicesChanged += (_, e) =>
        {
            if (e.Added.IsEmpty)
                return;
            rgbNetThread = Environment.CurrentManagedThreadId;
            deviceAdded.Wait(Timeout);
        };

        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));

        Wait.Until(() => deviceAdded.IsSet, Timeout).ShouldBeTrue();
        rgbNetThread.ShouldNotBe(-1);
        addedThread.ShouldNotBe(rgbNetThread);
    }

    [Fact]
    public void ADeviceEventHandler_ThatDisablesTheDeviceProvider_DoesNotDeadlock()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        TimeSpan? handlerDuration = null;
        Devices.DeviceAdded += (_, _) =>
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            DisableFeature(provider);
            handlerDuration = stopwatch.Elapsed;
        };

        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));

        // Disabling runs on the handler's thread, the device service removes the devices right there
        Wait.Until(() => handlerDuration != null, Timeout).ShouldBeTrue();
        handlerDuration!.Value.ShouldBeLessThan(TimeSpan.FromSeconds(2));
        WaitForDeviceService();
        provider.IsEnabled.ShouldBeFalse();
        Devices.Devices.ShouldBeEmpty();
    }

    [Fact]
    public void ADeviceEventHandler_ThatEnablesADeviceProvider_DoesNotDeadlock()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        OtherTestDeviceProvider other = new();
        other.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));
        TimeSpan? handlerDuration = null;
        Devices.DeviceAdded += (_, e) =>
        {
            if (e.Device.DeviceProvider != provider)
                return;
            Stopwatch stopwatch = Stopwatch.StartNew();
            EnableFeature(other);
            handlerDuration = stopwatch.Elapsed;
        };

        provider.AddDevice(DeviceLayoutSerializer.Load(Headset));

        // Enabling runs on another thread and gives up after 15 seconds. Its devices are added once the handler returned,
        // the handler is waiting for the enabling
        Wait.Until(() => handlerDuration != null, TimeSpan.FromSeconds(20)).ShouldBeTrue();
        handlerDuration!.Value.ShouldBeLessThan(TimeSpan.FromSeconds(2));
        Wait.Until(() => Devices.Devices.Count == 3, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        other.IsEnabled.ShouldBeTrue();
        Devices.Devices.Count(d => d.DeviceProvider == other).ShouldBe(1);
    }

    [Fact]
    public void ADeviceEventHandler_CanChangeDevicesRightAway()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        bool disabledInHandler = false;
        Devices.DeviceAdded += (_, e) =>
        {
            Devices.DisableDevice(e.Device);
            disabledInHandler = !e.Device.IsEnabled;
        };

        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));

        Wait.Until(() => Devices.Devices.Count == 2, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        disabledInHandler.ShouldBeTrue();
        Devices.EnabledDevices.ShouldHaveSingleItem().RgbDevice.DeviceInfo.DeviceType.ShouldBe(RGBDeviceType.Keyboard);
    }

    // Features of the same type share their ID, a second provider needs a type of its own
    private class OtherTestDeviceProvider : TestDeviceProvider;
}
