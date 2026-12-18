using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Storage.Entities.Surface;
using Artemis.Storage.Repositories.Interfaces;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Some providers identify devices by the slot they're connected to, a device of another model on the same slot gets the
///     same device ID. It doesn't get the settings of the other model, those are kept apart until that model comes back
/// </summary>
public class DeviceSlotTests : ServiceTestBase
{
    private const string LKeyboard = "Artemis L keyboard";
    private const string TklKeyboard = "Artemis TKL keyboard";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private IDeviceRepository Repository => Resolve<IDeviceRepository>();

    [Fact]
    public void AnotherModelOnTheSlotOfAStoredDevice_GetsSettingsOfItsOwn()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.Keyboard(LKeyboard));
        ArtemisDevice keyboard = Devices.Devices.Single();
        string deviceId = keyboard.Identifier;
        StoreSettings(keyboard, 300, 0.5f);
        DisableFeature(provider);

        provider.ReplaceDevice(0, DeviceLayoutSerializer.Load(TestLayouts.Keyboard(TklKeyboard)));
        EnableFeature(provider);

        ArtemisDevice tkl = Devices.Devices.ShouldHaveSingleItem();
        (tkl.Identifier, tkl.RgbDevice.DeviceInfo.Model).ShouldBe((deviceId, TklKeyboard));
        tkl.X.ShouldNotBe(300);
        tkl.RedScale.ShouldBe(1);
        Repository.Get(deviceId).ShouldNotBeNull().Model.ShouldBe(TklKeyboard);
        ShouldBeKeptApart(LKeyboard, 300, 0.5f);
    }

    [Fact]
    public void AModelThatComesBackToItsSlot_GetsItsSettingsBack()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.Keyboard(LKeyboard));
        string deviceId = Devices.Devices.Single().Identifier;
        StoreSettings(Devices.Devices.Single(), 300, 0.5f);
        DisableFeature(provider);
        provider.ReplaceDevice(0, DeviceLayoutSerializer.Load(TestLayouts.Keyboard(TklKeyboard)));
        EnableFeature(provider);
        StoreSettings(Devices.Devices.Single(), 50, 0.8f);
        DisableFeature(provider);

        provider.ReplaceDevice(0, DeviceLayoutSerializer.Load(TestLayouts.Keyboard(LKeyboard)));
        EnableFeature(provider);

        ArtemisDevice keyboard = Devices.Devices.ShouldHaveSingleItem();
        (keyboard.Identifier, keyboard.RgbDevice.DeviceInfo.Model).ShouldBe((deviceId, LKeyboard));
        (keyboard.X, keyboard.RedScale).ShouldBe((300f, 0.5f));
        ShouldBeKeptApart(TklKeyboard, 50, 0.8f);
        Repository.GetAll().Count.ShouldBe(2);
    }

    [Fact]
    public void AnotherModelArrivingOnTheSlotWhileRunning_IsANewDevice()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.Keyboard(LKeyboard));
        ArtemisDevice keyboard = Devices.Devices.Single();
        StoreSettings(keyboard, 300, 0.5f);

        provider.ReplaceDevice(0, DeviceLayoutSerializer.Load(TestLayouts.Keyboard(TklKeyboard)));

        Wait.Until(() => Devices.Devices.Count == 1 && !ReferenceEquals(Devices.Devices.Single(), keyboard), Timeout).ShouldBeTrue();
        WaitForDeviceService();
        ArtemisDevice tkl = Devices.Devices.Single();
        (tkl.Identifier, tkl.RgbDevice.DeviceInfo.Model).ShouldBe((keyboard.Identifier, TklKeyboard));
        tkl.RedScale.ShouldBe(1);
        ShouldBeKeptApart(LKeyboard, 300, 0.5f);
    }

    private void StoreSettings(ArtemisDevice device, float x, float redScale)
    {
        (device.X, device.RedScale) = (x, redScale);
        Devices.SaveDevice(device);
        WaitForDeviceService();
    }

    private void ShouldBeKeptApart(string model, float x, float redScale)
    {
        ArtemisOfflineDevice offline = Devices.GetOfflineDevices().ShouldHaveSingleItem();
        (offline.Model, offline.IsLegacy).ShouldBe((model, false));
        DeviceEntity stored = Repository.Get(offline.Identifier).ShouldNotBeNull();
        (stored.X, stored.RedScale).ShouldBe((x, redScale));
    }
}
