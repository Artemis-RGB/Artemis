using System.IO.Compression;
using System.Security.Cryptography;
using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Plugins.LayerBrushes;
using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Storage.Entities.Profile;
using RGB.NET.Core;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Exported profiles don't contain RGB.NET device IDs, which hold serial numbers, MAC addresses and device paths, but
///     a hash of them that only this installation can match to its devices again.
/// </summary>
public class ProfileExportDeviceIdentifierTests : ProfileServiceTestBase
{
    private const string LegacyIdentifier = "Test keyboard-Artemis-Test keyboard-Keyboard";

    [Fact]
    public async Task Export_HashesTheDeviceIdsOfTheLeds()
    {
        (ProfileConfiguration configuration, ArtemisDevice keyboard) = CreateProfileWithKeyboardLayer();
        DeviceId deviceId = DeviceId.Parse(keyboard.Identifier);

        List<LedEntity> leds = await ExportLeds(configuration);

        leds.Count.ShouldBe(keyboard.Leds.Count);
        leds.ShouldAllBe(l => l.DeviceIdentifier.StartsWith(deviceId.Provider + ":#"));
        leds.ShouldAllBe(l => !l.DeviceIdentifier.Contains(deviceId.HardwareKey));
        leds.Select(l => l.DeviceIdentifier).Distinct().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Export_DoesNotChangeTheProfile()
    {
        (ProfileConfiguration configuration, ArtemisDevice keyboard) = CreateProfileWithKeyboardLayer();

        await (await ProfileService.ExportProfile(configuration)).DisposeAsync();

        configuration.Entity.Profile.Layers.Single().Leds.ShouldAllBe(l => l.DeviceIdentifier == keyboard.Identifier);
    }

    [Fact]
    public async Task Export_UsesTheSameHashesAfterARestart()
    {
        (ProfileConfiguration configuration, _) = CreateProfileWithKeyboardLayer();
        List<LedEntity> before = await ExportLeds(configuration);

        IProfileService restarted = CreateNewProfileService();
        ProfileConfiguration reloaded = restarted.ProfileCategories.SelectMany(c => c.ProfileConfigurations).Single(c => c.ProfileId == configuration.ProfileId);
        List<LedEntity> after = await ExportLeds(reloaded, restarted);

        after.Select(l => l.DeviceIdentifier).ShouldBe(before.Select(l => l.DeviceIdentifier));
    }

    [Fact]
    public async Task Import_OnTheSameInstallation_FindsTheDevicesAgain()
    {
        (ProfileConfiguration configuration, ArtemisDevice keyboard) = CreateProfileWithKeyboardLayer();
        await using Stream export = await ProfileService.ExportProfile(configuration);

        ProfileConfiguration imported = await ProfileService.ImportProfile(export, General, true, false, null);

        Layer layer = ProfileService.ActivateProfile(imported).GetAllLayers().Single();
        layer.Leds.Count.ShouldBe(keyboard.Leds.Count);
        layer.Leds.ShouldAllBe(l => l.Device == keyboard);
    }

    [Fact]
    public async Task Import_OfADisconnectedDevice_RestoresItsDeviceId()
    {
        (ProfileConfiguration configuration, ArtemisDevice keyboard) = CreateProfileWithKeyboardLayer();
        string identifier = keyboard.Identifier;
        await using Stream export = await ProfileService.ExportProfile(configuration);
        DisableFeature(keyboard.DeviceProvider);

        ProfileConfiguration imported = await ProfileService.ImportProfile(export, General, true, false, null);

        imported.Entity.Profile.Layers.Single().Leds.ShouldAllBe(l => l.DeviceIdentifier == identifier);
    }

    [Fact]
    public void Hash_KeepsIdentifiersThatAreNotDeviceIds()
    {
        ExportedDeviceIdentifiers.Hash(LegacyIdentifier, NewKey()).ShouldBe(LegacyIdentifier);
    }

    [Fact]
    public void Hash_KeepsIdentifiersThatAreAlreadyHashed()
    {
        // An imported profile with devices this installation doesn't know is exported with the hashes it came with
        string hash = ExportedDeviceIdentifiers.Hash("Corsair:SERIAL123", NewKey());

        ExportedDeviceIdentifiers.Hash(hash, NewKey()).ShouldBe(hash);
    }

    [Fact]
    public void Hash_DependsOnTheKey()
    {
        ExportedDeviceIdentifiers.Hash("Corsair:SERIAL123", NewKey()).ShouldNotBe(ExportedDeviceIdentifiers.Hash("Corsair:SERIAL123", NewKey()));
    }

    [Fact]
    public void RestoreLeds_LeavesHashesOfAnotherInstallation()
    {
        ProfileEntity profile = CreateProfileEntity("Corsair:SERIAL123", LegacyIdentifier);
        ExportedDeviceIdentifiers.HashLeds(profile, NewKey());
        string hash = profile.Layers[0].Leds[0].DeviceIdentifier;

        ExportedDeviceIdentifiers.RestoreLeds(profile, NewKey(), ["Corsair:SERIAL123", LegacyIdentifier]);

        profile.Layers[0].Leds.Select(l => l.DeviceIdentifier).ShouldBe([hash, LegacyIdentifier]);
    }

    [Fact]
    public void RestoreLeds_RestoresTheIdentifiersOfKnownDevices()
    {
        byte[] key = NewKey();
        ProfileEntity profile = CreateProfileEntity("Corsair:SERIAL123", "Corsair:SERIAL456", LegacyIdentifier);
        ExportedDeviceIdentifiers.HashLeds(profile, key);

        ExportedDeviceIdentifiers.RestoreLeds(profile, key, ["Corsair:SERIAL123", LegacyIdentifier]);

        List<string> identifiers = profile.Layers[0].Leds.Select(l => l.DeviceIdentifier).ToList();
        identifiers[0].ShouldBe("Corsair:SERIAL123");
        identifiers[1].ShouldStartWith("Corsair:#");
        identifiers[2].ShouldBe(LegacyIdentifier);
    }

    private (ProfileConfiguration Configuration, ArtemisDevice Keyboard) CreateProfileWithKeyboardLayer()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Resolve<IDeviceService>().Devices.Single();
        TestLayerBrushProvider brushes = EnableFeature(new TestLayerBrushProvider());

        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        Profile profile = ProfileService.ActivateProfile(configuration);
        AddLayer<SolidColorTestBrush>(profile, brushes, keyboard.Leds);
        ProfileService.SaveProfile(profile, true);
        return (configuration, keyboard);
    }

    private async Task<List<LedEntity>> ExportLeds(ProfileConfiguration configuration, IProfileService? profileService = null)
    {
        await using Stream export = await (profileService ?? ProfileService).ExportProfile(configuration);
        using ZipArchive archive = new(export, ZipArchiveMode.Read);
        using StreamReader reader = new(archive.GetEntry("profile.json")!.Open());
        return CoreJson.Deserialize<ProfileEntity>(await reader.ReadToEndAsync()).Layers.Single().Leds;
    }

    private static ProfileEntity CreateProfileEntity(params string[] deviceIdentifiers)
    {
        LayerEntity layer = new();
        layer.Leds.AddRange(deviceIdentifiers.Select(i => new LedEntity {LedName = "Keyboard_A", DeviceIdentifier = i}));
        ProfileEntity profile = new();
        profile.Layers.Add(layer);
        return profile;
    }

    private static byte[] NewKey()
    {
        return RandomNumberGenerator.GetBytes(32);
    }
}
