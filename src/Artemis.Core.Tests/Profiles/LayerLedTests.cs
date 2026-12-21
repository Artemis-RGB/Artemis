using Artemis.Core.Tests.Infrastructure.Plugins.LayerBrushes;
using Artemis.Core.Tests.Infrastructure.Rendering;
using Artemis.Storage.Entities.Profile;
using RGB.NET.Core;

namespace Artemis.Core.Tests.Profiles;

/// <summary>
///     Covers how layers keep their LEDs while devices go away and come back, the way ProfileService repopulates LEDs when
///     devices are added, removed, enabled or disabled
/// </summary>
public class LayerLedTests : RenderTestBase
{
    private static readonly LedId[] LayerLeds = [LedId.Keyboard_W, LedId.Keyboard_A, LedId.Keyboard_S, LedId.Keyboard_D];

    [Fact]
    public void DisconnectedDevice_KeepsItsLedsWhenSaved()
    {
        Profile profile = CreateProfileWithLayer();

        profile.PopulateLeds([]);
        profile.PopulateLeds([]);
        ProfileEntity saved = Harness.Save(profile);

        StoredLedNames(saved).ShouldBe(LayerLeds.Select(l => l.ToString()), ignoreOrder: true);
        Harness.Load(saved).GetAllLayers().Single().Leds.Select(l => l.RgbLed.Id).ShouldBe(LayerLeds, ignoreOrder: true);
    }

    [Fact]
    public void ReconnectedDevice_IsSavedOnce()
    {
        Profile profile = CreateProfileWithLayer();

        profile.PopulateLeds([]);
        profile.PopulateLeds([Keyboard]);
        ProfileEntity saved = Harness.Save(profile);

        StoredLedNames(saved).ShouldBe(LayerLeds.Select(l => l.ToString()), ignoreOrder: true);
    }

    [Fact]
    public void LedRemovedAfterReconnect_StaysRemoved()
    {
        Profile profile = CreateProfileWithLayer();
        profile.PopulateLeds([]);
        profile.PopulateLeds([Keyboard]);

        profile.GetAllLayers().Single().RemoveLed(Led(LedId.Keyboard_W));
        Profile reloaded = Harness.SaveAndReload(profile);

        reloaded.GetAllLayers().Single().Leds.Select(l => l.RgbLed.Id).ShouldBe([LedId.Keyboard_A, LedId.Keyboard_S, LedId.Keyboard_D], ignoreOrder: true);
    }

    [Fact]
    public void StoredDuplicateLeds_AreSavedOnce()
    {
        // Profiles saved while LEDs got duplicated contain the same LED more than once
        ProfileEntity entity = Harness.Save(CreateProfileWithLayer());
        LayerEntity layerEntity = entity.Layers.Single();
        layerEntity.Leds.AddRange(layerEntity.Leds.Select(l => new LedEntity {DeviceIdentifier = l.DeviceIdentifier, LedName = l.LedName, PhysicalLayout = l.PhysicalLayout}).ToList());

        Profile loaded = Harness.Load(entity);
        ProfileEntity saved = Harness.Save(loaded);

        loaded.GetAllLayers().Single().Leds.Count.ShouldBe(LayerLeds.Length);
        StoredLedNames(saved).ShouldBe(LayerLeds.Select(l => l.ToString()), ignoreOrder: true);
    }

    [Fact]
    public void LedsStoredUnderTheLegacyDeviceIdentifier_AreFoundAndSavedUnderTheDeviceId()
    {
        // Profiles from before RGB.NET 4 refer to devices by the identifier Artemis used back then
        ProfileEntity entity = Harness.Save(CreateProfileWithLayer());
        foreach (LedEntity led in entity.Layers.Single().Leds)
            led.DeviceIdentifier = Keyboard.LegacyIdentifier;

        Profile loaded = Harness.Load(entity);
        ProfileEntity saved = Harness.Save(loaded);

        Keyboard.LegacyIdentifier.ShouldNotBe(Keyboard.Identifier);
        loaded.GetAllLayers().Single().Leds.Select(l => l.RgbLed.Id).ShouldBe(LayerLeds, ignoreOrder: true);
        saved.Layers.Single().Leds.Select(l => l.DeviceIdentifier).ShouldAllBe(id => id == Keyboard.Identifier);
        StoredLedNames(saved).ShouldBe(LayerLeds.Select(l => l.ToString()), ignoreOrder: true);
    }

    private Profile CreateProfileWithLayer()
    {
        Profile profile = Harness.CreateProfile();
        Harness.AddLayer<SolidColorTestBrush>(profile.GetRootFolder(), Leds(LayerLeds));
        // Layers populate their LEDs from what was last saved, like profiles loaded from storage
        Harness.Save(profile);
        return profile;
    }

    private static IEnumerable<string> StoredLedNames(ProfileEntity entity)
    {
        return entity.Layers.Single().Leds.Select(l => l.LedName);
    }
}
