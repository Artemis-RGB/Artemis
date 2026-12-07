using RGB.NET.Core;

namespace Artemis.Core.Tests.Profiles.Adaption;

/// <summary>
///     Zone settings decide the LEDs of the layers assigned to them, on whatever devices the user has
/// </summary>
public class ZoneTests : AdaptionTestBase
{
    [Fact]
    public void ALayerInAZone_GetsTheLedsTheRulesOfTheZonePick()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.Keyboard});
        Layer layer = AddLayer(profile, Leds(strip, LedId.LedStripe1));

        layer.ZoneId = zone.Id;

        LedIdsOn(layer, keyboard).ShouldBe(AllLedIds(keyboard));
        LedIdsOn(layer, strip).ShouldBeEmpty("the zone replaces the LEDs the layer had");
    }

    [Fact]
    public void AZone_PicksUpDevicesThatAreAddedLater()
    {
        AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        profile.PopulateLeds(Devices);

        LedIdsOn(layer, strip).ShouldBe(AllLedIds(strip));
    }

    [Fact]
    public void PickedLeds_ReplaceTheRulesOnTheirDevice()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.Keyboard});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        zone.PickLeds(Picks(keyboard, Leds(keyboard, LedId.Keyboard_Q, LedId.Keyboard_E)));

        LedIdsOn(layer, keyboard).ShouldBe([LedId.Keyboard_Q, LedId.Keyboard_E], ignoreOrder: true);
    }

    [Fact]
    public void DevicesWithoutPickedLeds_KeepFollowingTheRules()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        zone.PickLeds(Picks(keyboard, Leds(keyboard, LedId.Keyboard_Q)));

        LedIdsOn(layer, keyboard).ShouldBe([LedId.Keyboard_Q]);
        LedIdsOn(layer, strip).ShouldBe(AllLedIds(strip), "only the keyboard was changed");
    }

    [Fact]
    public void PickingNoLedsOnADevice_LeavesTheDeviceOut()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        zone.PickLeds(Picks(strip));

        LedIdsOn(layer, keyboard).ShouldBe(AllLedIds(keyboard));
        LedIdsOn(layer, strip).ShouldBeEmpty();
    }

    [Fact]
    public void ADeviceAddedLater_FollowsTheRulesUntilItsLedsArePicked()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;
        zone.PickLeds(Picks(keyboard, Leds(keyboard, LedId.Keyboard_Q)));

        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        profile.PopulateLeds(Devices);

        LedIdsOn(layer, strip).ShouldBe(AllLedIds(strip));
    }

    [Fact]
    public void FollowRules_UndoesThePicksOfOneDevice()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;
        zone.PickLeds(Picks(keyboard, Leds(keyboard, LedId.Keyboard_Q)));
        zone.PickLeds(Picks(strip));

        zone.FollowRules(keyboard);

        zone.IsPicked(keyboard).ShouldBeFalse();
        zone.IsPicked(strip).ShouldBeTrue();
        LedIdsOn(layer, keyboard).ShouldBe(AllLedIds(keyboard));
        LedIdsOn(layer, strip).ShouldBeEmpty();
    }

    [Fact]
    public void FollowRules_OnTheLastPickedDevice_ResetsTheZone()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});
        zone.PickLeds(Picks(keyboard, Leds(keyboard, LedId.Keyboard_Q)));

        zone.FollowRules(keyboard);

        zone.Value.ShouldBeNull("nothing is picked any more, so the zone is back at its default");
    }

    [Fact]
    public void PickingTheSameLedsAgain_DoesNotRaiseAChange()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});
        zone.PickLeds(Picks(keyboard, Leds(keyboard, LedId.Keyboard_Q, LedId.Keyboard_W)));
        int changes = 0;
        profile.Configuration.ConfigurationChanged += (_, _) => changes++;

        zone.PickLeds(Picks(keyboard, Leds(keyboard, LedId.Keyboard_W, LedId.Keyboard_Q)));

        changes.ShouldBe(0);
    }

    [Fact]
    public void ResettingAZone_GoesBackToTheRules()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.Keyboard});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;
        zone.PickLeds(Picks(keyboard));

        zone.ResetToDefault();

        LedIdsOn(layer, keyboard).ShouldBe(AllLedIds(keyboard));
        LedIdsOn(layer, strip).ShouldBeEmpty();
    }

    [Fact]
    public void AZoneWithTheRemainingLeds_GetsEveryLedNoOtherZoneUses()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem movement = AddZone(profile, new KeyboardSectionAdaptionHint {Section = KeyboardSection.Movement});
        ConfigurationZoneItem everythingElse = AddZone(profile);
        everythingElse.IncludeRemainingLeds = true;
        Layer movementLayer = AddLayer(profile, "Movement");
        Layer backgroundLayer = AddLayer(profile, "Background");

        movementLayer.ZoneId = movement.Id;
        backgroundLayer.ZoneId = everythingElse.Id;

        backgroundLayer.Leds.Count.ShouldBe(keyboard.Leds.Count + strip.Leds.Count - 4);
        backgroundLayer.Leds.ShouldNotContain(Led(keyboard, LedId.Keyboard_W));
        LedIdsOn(backgroundLayer, strip).ShouldBe(AllLedIds(strip));
    }

    [Fact]
    public void ChangingTheRulesOfAZone_UpdatesItsLayers()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.Keyboard});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        ((DeviceAdaptionHint) zone.Rules.Single()).DeviceType = RGBDeviceType.LedStripe;

        LedIdsOn(layer, keyboard).ShouldBeEmpty();
        LedIdsOn(layer, strip).ShouldBe(AllLedIds(strip));
    }

    [Fact]
    public void LeavingAZone_KeepsTheLedsTheLayerHad()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.Keyboard});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        layer.ZoneId = null;
        zone.PickLeds(Picks(keyboard));

        LedIdsOn(layer, keyboard).ShouldBe(AllLedIds(keyboard), "the layer no longer follows the zone");
    }

    [Fact]
    public void ALayerInAZoneThatNoLongerExists_KeepsItsLeds()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        Layer layer = AddLayer(profile, Leds(keyboard, LedId.Keyboard_A));

        layer.ZoneId = Guid.NewGuid();

        LedIdsOn(layer, keyboard).ShouldBe([LedId.Keyboard_A]);
    }

    [Fact]
    public void TheZoneOfALayer_IsSaved()
    {
        AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        Layer layer = AddLayer(profile);
        Guid zoneId = Guid.NewGuid();
        layer.ZoneId = zoneId;

        Profile loaded = Harness.SaveAndReload(profile);

        loaded.GetAllLayers().Single().ZoneId.ShouldBe(zoneId);
    }

    [Fact]
    public void PaintedLeds_AreTheLedsTheZoneStartsWith()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile);
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        Paint(zone, Leds(keyboard, LedId.Keyboard_W, LedId.Keyboard_A, LedId.Keyboard_S, LedId.Keyboard_D));

        LedIdsOn(layer, keyboard).ShouldBe([LedId.Keyboard_W, LedId.Keyboard_A, LedId.Keyboard_S, LedId.Keyboard_D], ignoreOrder: true);
        LedIdsOn(layer, strip).ShouldBeEmpty();
        zone.IsChanged.ShouldBeFalse("what the author painted is the default");
    }

    [Fact]
    public void PaintingKeys_TakesTheSameKeysOnOtherKeyboards()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile);
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;
        Paint(zone, Leds(keyboard, LedId.Keyboard_W, LedId.Keyboard_A, LedId.Keyboard_S, LedId.Keyboard_D));

        ArtemisDevice otherKeyboard = AddDevice(AdaptionLayouts.KeyboardTklAnsi, 0, 300);
        profile.PopulateLeds(Devices);

        otherKeyboard.Identifier.ShouldNotBe(keyboard.Identifier);
        LedIdsOn(layer, otherKeyboard).ShouldBe([LedId.Keyboard_W, LedId.Keyboard_A, LedId.Keyboard_S, LedId.Keyboard_D], ignoreOrder: true);
    }

    [Fact]
    public void PaintingAWholeDevice_TakesEveryDeviceOfItsType()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile);
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;
        Paint(zone, keyboard.Leds.ToArray());

        ArtemisDevice otherKeyboard = AddDevice(AdaptionLayouts.KeyboardTklAnsi, 0, 300);
        ArtemisDevice headset = AddDevice(AdaptionLayouts.Headset, 0, 500);
        profile.PopulateLeds(Devices);

        zone.Rules.Single().ShouldBeOfType<DeviceAdaptionHint>().DeviceType.ShouldBe(RGBDeviceType.Keyboard);
        LedIdsOn(layer, otherKeyboard).ShouldBe(AllLedIds(otherKeyboard));
        LedIdsOn(layer, headset).ShouldBeEmpty("no headset was painted");
    }

    [Fact]
    public void PaintingEveryDevice_TakesEveryDeviceOnOtherSetups()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile);
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;
        Paint(zone, keyboard.Leds.Concat(strip.Leds).ToArray());

        ArtemisDevice headset = AddDevice(AdaptionLayouts.Headset, 0, 500);
        profile.PopulateLeds(Devices);

        zone.Rules.Single().ShouldBeOfType<DeviceAdaptionHint>().DeviceType.ShouldBe(RGBDeviceType.All);
        LedIdsOn(layer, headset).ShouldBe(AllLedIds(headset));
    }

    [Fact]
    public void PaintingAgain_ReplacesTheRules()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});

        Paint(zone, [..keyboard.Leds, Led(strip, LedId.LedStripe1)]);

        zone.Rules.Count.ShouldBe(2);
        zone.Rules.OfType<DeviceAdaptionHint>().Single().DeviceType.ShouldBe(RGBDeviceType.Keyboard);
        LedsAdaptionHint stripRule = zone.Rules.OfType<LedsAdaptionHint>().Single();
        stripRule.DeviceType.ShouldBe(RGBDeviceType.LedStripe);
        stripRule.LedIds.ShouldBe([LedId.LedStripe1]);
    }

    [Fact]
    public void PaintingNothing_LeavesTheZoneEmpty()
    {
        AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.All});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        Paint(zone);

        zone.Rules.ShouldBeEmpty();
        layer.Leds.ShouldBeEmpty();
    }

    [Fact]
    public void AUserPickOnTopOfPaintedLeds_ChangesOnlyThatDevice()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile);
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;
        Paint(zone, keyboard.Leds.ToArray());

        zone.PickLeds(Picks(strip, Led(strip, LedId.LedStripe1)));

        LedIdsOn(layer, keyboard).ShouldBe(AllLedIds(keyboard));
        LedIdsOn(layer, strip).ShouldBe([LedId.LedStripe1]);
        zone.IsChanged.ShouldBeTrue();
    }

    [Fact]
    public void ARuleForADeviceTypeTheAuthorDoesNotHave_SurvivesPainting()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.LedStripe});
        Layer layer = AddLayer(profile);
        layer.ZoneId = zone.Id;

        Paint(zone, Leds(keyboard, LedId.Keyboard_W));
        ArtemisDevice strip = AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        profile.PopulateLeds(Devices);

        zone.Rules.OfType<DeviceAdaptionHint>().Single().DeviceType.ShouldBe(RGBDeviceType.LedStripe);
        LedIdsOn(layer, strip).ShouldBe(AllLedIds(strip));
        LedIdsOn(layer, keyboard).ShouldBe([LedId.Keyboard_W]);
    }

    [Fact]
    public void ARuleForADeviceTypeTheAuthorHas_IsReplacedByPainting()
    {
        ArtemisDevice keyboard = AddDevice(AdaptionLayouts.KeyboardAnsi);
        AddDevice(AdaptionLayouts.LedStrip, 0, 200);
        Profile profile = CreateProfile();
        ConfigurationZoneItem zone = AddZone(profile, new DeviceAdaptionHint {DeviceType = RGBDeviceType.LedStripe});

        Paint(zone, Leds(keyboard, LedId.Keyboard_W));

        zone.Rules.ShouldHaveSingleItem().ShouldBeOfType<LedsAdaptionHint>().DeviceType.ShouldBe(RGBDeviceType.Keyboard);
    }

    private void Paint(ConfigurationZoneItem zone, params ArtemisLed[] leds)
    {
        // Like the designer, where the value follows the default while the author paints
        zone.PickDefaultLeds(leds, Devices);
        zone.ResetToDefault();
    }

    private Profile CreateProfile()
    {
        // Like ProfileService.ActivateProfile, which places the LEDs before the profile renders
        Profile profile = Harness.CreateProfile();
        profile.PopulateLeds(Devices);
        return profile;
    }

    private static Dictionary<ArtemisDevice, IReadOnlyCollection<ArtemisLed>> Picks(ArtemisDevice device, params ArtemisLed[] leds)
    {
        return new Dictionary<ArtemisDevice, IReadOnlyCollection<ArtemisLed>> {[device] = leds};
    }

    private static ConfigurationZoneItem AddZone(Profile profile, params IAdaptionHint[] rules)
    {
        ConfigurationZoneItem zone = new() {Name = "Zone"};
        foreach (IAdaptionHint rule in rules)
            zone.Rules.Add(rule);

        ConfigurationSection section = new(profile.Configuration) {Name = "Zones"};
        section.Items.Add(zone);
        profile.Configuration.ConfigurationSections.Add(section);
        return zone;
    }
}
