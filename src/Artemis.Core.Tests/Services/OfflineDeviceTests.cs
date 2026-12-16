using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Storage.Entities.Surface;
using Artemis.Storage.Repositories.Interfaces;
using RGB.NET.Core;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Devices Artemis has settings for that aren't present can be listed and forgotten, so are disconnected devices
/// </summary>
public class OfflineDeviceTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private IDeviceRepository Repository => Resolve<IDeviceRepository>();
    private RGBSurface Surface => Resolve<IRenderService>().Surface;

    [Fact]
    public void DevicesOfADisabledDeviceProvider_AreOffline()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        ArtemisDevice keyboard = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        IRGBDeviceInfo info = keyboard.RgbDevice.DeviceInfo;
        Devices.GetOfflineDevices().ShouldBeEmpty();

        DisableFeature(provider);

        IReadOnlyList<ArtemisOfflineDevice> offline = Devices.GetOfflineDevices();
        offline.Select(d => d.DeviceType).ShouldBe([RGBDeviceType.Keyboard, RGBDeviceType.LedStripe], ignoreOrder: true);
        ArtemisOfflineDevice offlineKeyboard = offline.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        (offlineKeyboard.Identifier, offlineKeyboard.IsLegacy, offlineKeyboard.LegacyIdentifier).ShouldBe((keyboard.Identifier, false, null));
        (offlineKeyboard.Name, offlineKeyboard.Manufacturer, offlineKeyboard.Model).ShouldBe((info.DeviceName, info.Manufacturer, info.Model));
        offlineKeyboard.LastSeen.ShouldNotBeNull().ShouldBeGreaterThanOrEqualTo(before);
        offlineKeyboard.IsEnabled.ShouldBeTrue();
        offlineKeyboard.PluginGuid.ShouldBe(TestPlugin.Plugin.Guid);
    }

    [Fact]
    public void LegacyDeviceThatWasNotSeenSince_IsOffline()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);
        Repository.Add(new DeviceEntity {Id = "Corsair K95-Corsair-K95-Keyboard", DeviceProvider = TestPlugin.Plugin.Guid.ToString(), Scale = 1, IsEnabled = true});

        ArtemisOfflineDevice offline = Devices.GetOfflineDevices().ShouldHaveSingleItem();

        (offline.Identifier, offline.IsLegacy).ShouldBe(("Corsair K95-Corsair-K95-Keyboard", true));
        (offline.Name, offline.Manufacturer, offline.Model, offline.LastSeen).ShouldBe((null, null, null, null));
        offline.DeviceType.ShouldBe(RGBDeviceType.Keyboard);
    }

    [Fact]
    public void DisconnectedDevices_AreNotOffline()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();

        provider.LastRgbDeviceProvider!.SimulateDepart(keyboard.RgbDevice.Id);

        Wait.Until(() => keyboard.State == ArtemisDeviceState.Disconnected, Timeout).ShouldBeTrue();
        Devices.GetOfflineDevices().ShouldBeEmpty();
    }

    [Fact]
    public void ForgettingAnOfflineDevice_RemovesItsSettings()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        keyboard.X = 300;
        Devices.SaveDevice(keyboard);
        DisableFeature(provider);

        Devices.ForgetDevice(Devices.GetOfflineDevices().Single()).ShouldBeTrue();

        Devices.GetOfflineDevices().ShouldBeEmpty();
        Repository.GetAll().ShouldBeEmpty();
        // It comes back as a new device
        EnableFeature(provider);
        Devices.Devices.ShouldHaveSingleItem().X.ShouldNotBe(300);
    }

    [Fact]
    public void ForgettingAnOfflineDeviceThatIsPresentAgain_KeepsItsSettings()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        DisableFeature(provider);
        ArtemisOfflineDevice offline = Devices.GetOfflineDevices().Single();
        EnableFeature(provider);

        Devices.ForgetDevice(offline).ShouldBeFalse();

        Repository.Get(offline.Identifier).ShouldNotBeNull();
        Devices.Devices.ShouldHaveSingleItem();
    }

    [Fact]
    public void ForgettingADisconnectedDevice_RemovesItAndItsSettings()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        ArtemisDevice keyboard = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        provider.LastRgbDeviceProvider!.SimulateDepart(keyboard.RgbDevice.Id);
        Wait.Until(() => keyboard.State == ArtemisDeviceState.Disconnected, Timeout).ShouldBeTrue();
        List<string> events = [];
        bool returned = false;
        Devices.DeviceStateChanged += (_, e) => events.Add($"{e.Device.DeviceType} {e.NewState}");
        // Removed before it returns, so the settings can't be saved again after they were removed
        Devices.DeviceRemoved += (_, e) => events.Add($"{e.Device.DeviceType} removed{(returned ? " afterwards" : "")}");

        Devices.ForgetDevice(keyboard).ShouldBeTrue();
        returned = true;

        events.ShouldBe(["Keyboard Offline", "Keyboard removed"]);
        Devices.Devices.ShouldHaveSingleItem().DeviceType.ShouldBe(RGBDeviceType.LedStripe);
        provider.RgbDeviceProvider!.Devices.ShouldHaveSingleItem().DeviceInfo.DeviceType.ShouldBe(RGBDeviceType.LedStripe);
        Surface.Devices.ShouldNotContain(keyboard.RgbDevice);
        Repository.Get(keyboard.Identifier).ShouldBeNull();
        Devices.GetOfflineDevices().ShouldBeEmpty();

        // What RGB.NET reports about the removal afterwards changes nothing
        WaitForDeviceService();
        events.Count.ShouldBe(2);
    }

    [Fact]
    public void ForgettingAConnectedDevice_DoesNothing()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();

        Devices.ForgetDevice(keyboard).ShouldBeFalse();

        Devices.Devices.ShouldHaveSingleItem().ShouldBeSameAs(keyboard);
        Repository.Get(keyboard.Identifier).ShouldNotBeNull();
    }
}
