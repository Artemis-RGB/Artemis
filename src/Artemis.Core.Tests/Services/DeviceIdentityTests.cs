using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Storage.Entities.Surface;
using Artemis.Storage.Repositories.Interfaces;
using RGB.NET.Core;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Devices are identified by their RGB.NET device ID. Settings stored under the ID Artemis used before RGB.NET 4 move to
///     the device ID the first time the device is seen
/// </summary>
public class DeviceIdentityTests : ServiceTestBase
{
    private IDeviceService Devices => Resolve<IDeviceService>();
    private IDeviceRepository Repository => Resolve<IDeviceRepository>();

    [Fact]
    public void NewDevice_IsIdentifiedByItsRgbNetDeviceId()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        AddDeviceProvider(TestLayouts.KeyboardAnsi);

        ArtemisDevice keyboard = Devices.Devices.ShouldHaveSingleItem();
        IRGBDeviceInfo info = keyboard.RgbDevice.DeviceInfo;
        keyboard.Identifier.ShouldBe(keyboard.RgbDevice.Id.ToString());
        keyboard.LegacyIdentifier.ShouldBe($"{info.DeviceName}-{info.Manufacturer}-{info.Model}-{info.DeviceType}");

        DeviceEntity stored = Repository.Get(keyboard.Identifier).ShouldNotBeNull();
        (stored.IdKind, stored.LegacyId).ShouldBe((DeviceIdKind.DeviceId, null));
        (stored.Name, stored.Manufacturer, stored.Model, stored.DeviceType).ShouldBe((info.DeviceName, info.Manufacturer, info.Model, (int) RGBDeviceType.Keyboard));
        stored.LastSeen.ShouldNotBeNull().ShouldBeGreaterThanOrEqualTo(before);
    }

    [Fact]
    public void LegacyDevice_GetsItsStoredSettings()
    {
        (TestDeviceProvider provider, _, _) = StoreAsLegacyDevice(d => (d.X, d.Y, d.ZIndex, d.RedScale) = (120, 40, 3, 0.5f));

        EnableFeature(provider);

        ArtemisDevice keyboard = Devices.Devices.ShouldHaveSingleItem();
        (keyboard.X, keyboard.Y, keyboard.ZIndex, keyboard.RedScale).ShouldBe((120f, 40f, 3, 0.5f));
    }

    [Fact]
    public void LegacyDevice_IsMovedToItsDeviceId()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        (TestDeviceProvider provider, string legacyId, string deviceId) = StoreAsLegacyDevice(d => d.X = 120);

        EnableFeature(provider);

        Repository.Get(legacyId).ShouldBeNull();
        DeviceEntity stored = Repository.GetAll().ShouldHaveSingleItem();
        (stored.Id, stored.IdKind, stored.LegacyId, stored.X).ShouldBe((deviceId, DeviceIdKind.DeviceId, legacyId, 120f));
        stored.LastSeen.ShouldNotBeNull().ShouldBeGreaterThanOrEqualTo(before);
        Devices.Devices.ShouldHaveSingleItem().LegacyIdentifier.ShouldBe(legacyId);
    }

    [Fact]
    public void ClaimedDevice_KeepsItsSettingsAndLegacyIdentifierWhenItComesBack()
    {
        (TestDeviceProvider provider, string legacyId, _) = StoreAsLegacyDevice(d => d.X = 120);
        EnableFeature(provider);

        DisableFeature(provider);
        EnableFeature(provider);

        ArtemisDevice keyboard = Devices.Devices.ShouldHaveSingleItem();
        keyboard.X.ShouldBe(120);
        keyboard.LegacyIdentifier.ShouldBe(legacyId);
        Repository.GetAll().ShouldHaveSingleItem();
    }

    [Fact]
    public void LegacyDeviceOfAnotherPlugin_IsLeftAlone()
    {
        (TestDeviceProvider provider, string legacyId, string deviceId) = StoreAsLegacyDevice(d =>
        {
            d.X = 120;
            d.DeviceProvider = Guid.NewGuid().ToString();
        });

        EnableFeature(provider);

        Devices.Devices.ShouldHaveSingleItem().X.ShouldNotBe(120);
        Repository.Get(legacyId).ShouldNotBeNull().X.ShouldBe(120);
        Repository.Get(deviceId).ShouldNotBeNull().IdKind.ShouldBe(DeviceIdKind.DeviceId);
    }

    [Fact]
    public void DeviceStoredUnderItsDeviceId_WinsOverALegacyDevice()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        keyboard.X = 10;
        Devices.SaveDevice(keyboard);
        string legacyId = keyboard.LegacyIdentifier;
        DisableFeature(provider);
        Repository.Add(CreateLegacyEntity(legacyId, 120));

        EnableFeature(provider);

        Devices.Devices.ShouldHaveSingleItem().X.ShouldBe(10);
        Repository.Get(legacyId).ShouldNotBeNull().IdKind.ShouldBe(DeviceIdKind.Legacy);
    }

    [Fact]
    public void LegacyDeviceStoredUnderAnIdentifierOfTheDeviceProvider_IsClaimed()
    {
        (TestDeviceProvider provider, _, string deviceId) = StoreKeyboardAndForgetIt();
        Repository.Add(CreateLegacyEntity("WS2812B-Controller 1234 (Channel 1)", 120));
        provider.LegacyIdentifiers = _ => ["WS2812B-Controller 1234 (Channel 1)"];

        EnableFeature(provider);

        ArtemisDevice keyboard = Devices.Devices.ShouldHaveSingleItem();
        keyboard.X.ShouldBe(120);
        keyboard.LegacyIdentifier.ShouldBe("WS2812B-Controller 1234 (Channel 1)");
        DeviceEntity stored = Repository.GetAll().ShouldHaveSingleItem();
        (stored.Id, stored.LegacyId).ShouldBe((deviceId, "WS2812B-Controller 1234 (Channel 1)"));
    }

    [Fact]
    public void LegacyIdentifierArtemisBuilt_IsTriedBeforeThoseOfTheDeviceProvider()
    {
        (TestDeviceProvider provider, string legacyId, _) = StoreKeyboardAndForgetIt();
        Repository.Add(CreateLegacyEntity(legacyId, 50));
        Repository.Add(CreateLegacyEntity("Old name", 120));
        provider.LegacyIdentifiers = _ => ["Old name"];

        EnableFeature(provider);

        Devices.Devices.ShouldHaveSingleItem().X.ShouldBe(50);
        Repository.Get("Old name").ShouldNotBeNull().IdKind.ShouldBe(DeviceIdKind.Legacy);
    }

    [Fact]
    public void LegacyIdentifiersOfTheDeviceProvider_AreTriedInOrderUntilOneOfItsOwnDevicesIsFound()
    {
        (TestDeviceProvider provider, _, _) = StoreKeyboardAndForgetIt();
        DeviceEntity ofAnotherPlugin = CreateLegacyEntity("Name 2", 50);
        ofAnotherPlugin.DeviceProvider = Guid.NewGuid().ToString();
        Repository.Add(ofAnotherPlugin);
        Repository.Add(CreateLegacyEntity("Name 3", 120));
        Repository.Add(CreateLegacyEntity("Name 4", 200));
        provider.LegacyIdentifiers = _ => ["Name 1", "Name 2", "Name 3", "Name 4"];

        EnableFeature(provider);

        Devices.Devices.ShouldHaveSingleItem().LegacyIdentifier.ShouldBe("Name 3");
        Devices.Devices.Single().X.ShouldBe(120);
        Repository.Get("Name 2").ShouldNotBeNull().X.ShouldBe(50);
        Repository.Get("Name 4").ShouldNotBeNull().IdKind.ShouldBe(DeviceIdKind.Legacy);
    }

    [Fact]
    public void DeviceProviderFailingToProvideLegacyIdentifiers_StillAddsTheDevice()
    {
        (TestDeviceProvider provider, _, string deviceId) = StoreKeyboardAndForgetIt();
        Repository.Add(CreateLegacyEntity("Old name", 120));
        provider.LegacyIdentifiers = _ => throw new InvalidOperationException("Broken plugin");

        EnableFeature(provider);

        Devices.Devices.ShouldHaveSingleItem().X.ShouldNotBe(120);
        Repository.Get(deviceId).ShouldNotBeNull();
        Repository.Get("Old name").ShouldNotBeNull().IdKind.ShouldBe(DeviceIdKind.Legacy);
    }

    // Stores the keyboard of a new device provider the way Artemis did before RGB.NET 4, the provider is left disabled
    private (TestDeviceProvider Provider, string LegacyId, string DeviceId) StoreAsLegacyDevice(Action<DeviceEntity> configure)
    {
        (TestDeviceProvider provider, string legacyId, string deviceId) = StoreKeyboardAndForgetIt();
        DeviceEntity legacy = CreateLegacyEntity(legacyId, 0);
        configure(legacy);
        Repository.Add(legacy);
        return (provider, legacyId, deviceId);
    }

    // Adds the keyboard of a new device provider once to learn its IDs, then disables the provider and removes what was stored
    private (TestDeviceProvider Provider, string LegacyId, string DeviceId) StoreKeyboardAndForgetIt()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        IRGBDeviceInfo info = keyboard.RgbDevice.DeviceInfo;
        string legacyId = $"{info.DeviceName}-{info.Manufacturer}-{info.Model}-{info.DeviceType}";
        string deviceId = keyboard.Identifier;
        DisableFeature(provider);

        Repository.Remove(Repository.Get(deviceId)!);
        return (provider, legacyId, deviceId);
    }

    private DeviceEntity CreateLegacyEntity(string id, float x)
    {
        return new DeviceEntity
        {
            Id = id,
            DeviceProvider = TestPlugin.Plugin.Guid.ToString(),
            X = x,
            Scale = 1,
            ZIndex = 1,
            RedScale = 1,
            GreenScale = 1,
            BlueScale = 1,
            IsEnabled = true
        };
    }
}
