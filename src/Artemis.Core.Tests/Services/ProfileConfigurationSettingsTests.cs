using Artemis.Core.Tests.Infrastructure.Plugins.Nodes;
using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Core.Tests.Infrastructure.VisualScripting;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     The settings authors add to a profile so users can change it without opening the editor
/// </summary>
public class ProfileConfigurationSettingsTests : ProfileServiceTestBase
{
    [Fact]
    public void ANewSetting_StartsAtItsDefault()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");

        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 42);

        speed.BaseValue.ShouldBe(new Numeric(42));
        speed.ValueType.ShouldBe(typeof(Numeric));
    }

    [Theory]
    [InlineData(typeof(ConfigurationBooleanItem), typeof(bool))]
    [InlineData(typeof(ConfigurationNumericItem), typeof(Numeric))]
    [InlineData(typeof(ConfigurationStringItem), typeof(string))]
    [InlineData(typeof(ConfigurationSKColorItem), typeof(SKColor))]
    [InlineData(typeof(ConfigurationColorGradientItem), typeof(ColorGradient))]
    [InlineData(typeof(ConfigurationZoneItem), typeof(ZoneLedSelection))]
    public void ValueType_IsTheTypeOfTheValue(Type itemType, Type valueType)
    {
        ConfigurationInputItem item = (ConfigurationInputItem) Activator.CreateInstance(itemType)!;

        item.ValueType.ShouldBe(valueType);
    }

    [Fact]
    public void ChangingAValue_RaisesConfigurationChanged()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 42);
        int changes = 0;
        configuration.ConfigurationChanged += (_, _) => changes++;

        speed.Value = 60;

        changes.ShouldBe(1);
    }

    [Fact]
    public void EditingAGradientInPlace_RaisesConfigurationChanged()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationColorGradientItem colors = new() {Name = "Colors"};
        AddSetting(configuration, colors);
        int changes = 0;
        configuration.ConfigurationChanged += (_, _) => changes++;

        colors.Value!.Add(new ColorGradientStop(SKColors.White, 0.5f));

        changes.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void SavedSettings_LoadWithTheUsersValueAndTheAuthorsDefault()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 42);
        speed.Value = 60;
        ProfileService.SaveProfileCategory(General);

        ConfigurationNumericItem loaded = LoadAgain(configuration).ConfigurationInputItems.OfType<ConfigurationNumericItem>().Single();

        loaded.Id.ShouldBe(speed.Id);
        loaded.Value.ShouldBe(new Numeric(60));
        loaded.DefaultValue.ShouldBe(new Numeric(42));
    }

    [Fact]
    public void SavedZones_LoadWithTheirRulesAndTheDevicesTheUserPicked()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationZoneItem zone = new() {Name = "Accents", IncludeRemainingLeds = true};
        zone.Rules.Add(new KeyboardSectionAdaptionHint {Section = KeyboardSection.Movement});
        AddSetting(configuration, zone);
        zone.Value = new ZoneLedSelection {Devices = {["keyboard"] = ["Keyboard_W", "Keyboard_A"], ["strip"] = []}};
        ProfileService.SaveProfileCategory(General);

        ConfigurationZoneItem loaded = LoadAgain(configuration).ConfigurationZoneItems.Single();

        loaded.IncludeRemainingLeds.ShouldBeTrue();
        loaded.Rules.Single().ShouldBeOfType<KeyboardSectionAdaptionHint>().Section.ShouldBe(KeyboardSection.Movement);
        loaded.Value.ShouldNotBeNull();
        loaded.Value.Devices["keyboard"].ShouldBe(["Keyboard_W", "Keyboard_A"]);
        loaded.Value.Devices["strip"].ShouldBeEmpty();
        loaded.DefaultValue.ShouldBeNull("a zone follows its rules until the user picks devices");
    }

    [Fact]
    public void PaintedZones_LoadWithTheLedsTheAuthorPaintedAndTheirRules()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationZoneItem zone = new() {Name = "Movement"};
        zone.Rules.Add(new LedsAdaptionHint {DeviceType = RGBDeviceType.Keyboard, LedIds = [LedId.Keyboard_W, LedId.Keyboard_A]});
        zone.DefaultValue = new ZoneLedSelection {Devices = {["keyboard"] = ["Keyboard_W", "Keyboard_A"]}};
        AddSetting(configuration, zone);
        zone.ResetToDefault();
        ProfileService.SaveProfileCategory(General);

        ConfigurationZoneItem loaded = LoadAgain(configuration).ConfigurationZoneItems.Single();

        LedsAdaptionHint rule = loaded.Rules.Single().ShouldBeOfType<LedsAdaptionHint>();
        rule.DeviceType.ShouldBe(RGBDeviceType.Keyboard);
        rule.LedIds.ShouldBe([LedId.Keyboard_W, LedId.Keyboard_A]);
        loaded.DefaultValue.ShouldNotBeNull();
        loaded.DefaultValue.Devices["keyboard"].ShouldBe(["Keyboard_W", "Keyboard_A"]);
        loaded.IsChanged.ShouldBeFalse();
    }

    [Fact]
    public void ASettingNodeInTheActivationCondition_FindsItsSettingWhenTheProfileLoads()
    {
        TestNodeProvider nodes = EnableFeature(new TestNodeProvider());
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 42);
        nodes.AddNode<TestProfileSettingNode>(configuration.ActivationCondition).Storage = speed.Id;
        ProfileService.SaveProfileCategory(General);

        TestProfileSettingNode loaded = LoadAgain(configuration).ActivationCondition.Nodes.OfType<TestProfileSettingNode>().Single();

        loaded.Setting.ShouldNotBeNull();
        loaded.Output.Type.ShouldBe(typeof(Numeric));
        loaded.Evaluate();
        loaded.Output.Value.ShouldBe(new Numeric(42));
    }

    [Fact]
    public async Task ImportingACopy_KeepsTheIdsOfTheSettings()
    {
        ProfileConfiguration original = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(original, 42);
        ProfileService.SaveProfileCategory(General);

        await using Stream export = await ProfileService.ExportProfile(original);
        ProfileConfiguration copy = await ProfileService.ImportProfile(export, General, true, false, "copy");

        // Nodes refer to settings by ID, so a copy keeps working without rewriting its scripts
        copy.ProfileId.ShouldNotBe(original.ProfileId);
        copy.ConfigurationInputItems.Single().Id.ShouldBe(speed.Id);
    }

    [Fact]
    public void CopyConfigurationValues_TakesOverValuesOfMatchingSettings()
    {
        ProfileConfiguration oldVersion = ProfileService.CreateProfileConfiguration(General, "Old", "TestTube");
        ConfigurationNumericItem oldSpeed = AddSpeedSetting(oldVersion, 42);
        oldSpeed.Value = 60;
        ProfileConfiguration newVersion = ProfileService.CreateProfileConfiguration(General, "New", "TestTube");
        ConfigurationNumericItem newSpeed = new() {Id = oldSpeed.Id, Name = "Speed", DefaultValue = 50};
        newSpeed.ResetToDefault();
        ConfigurationNumericItem added = new() {Name = "Scale", DefaultValue = 100};
        added.ResetToDefault();
        AddSetting(newVersion, newSpeed, added);

        newVersion.CopyConfigurationValues(oldVersion);

        newSpeed.Value.ShouldBe(new Numeric(60));
        added.Value.ShouldBe(new Numeric(100));
    }

    [Fact]
    public void DuplicateItem_AddsACopyWithItsOwnIdRightAfterTheOriginal()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 42);
        speed.Maximum = 100;
        speed.Value = 60;
        ConfigurationSection section = configuration.ConfigurationSections.Single();
        section.Items.Add(new ConfigurationTextItem {Text = "After"});

        ConfigurationNumericItem copy = section.DuplicateItem(speed).ShouldBeOfType<ConfigurationNumericItem>();

        section.Items.IndexOf(copy).ShouldBe(1);
        copy.Id.ShouldNotBe(speed.Id);
        copy.Name.ShouldBe("Speed copy");
        copy.Maximum.ShouldBe(new Numeric(100));
        copy.DefaultValue.ShouldBe(new Numeric(42));
        copy.Value.ShouldBe(new Numeric(60));
    }

    [Fact]
    public void ResetConfigurationToDefaults_ResetsEverySetting()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 42);
        speed.Value = 60;

        configuration.ResetConfigurationToDefaults();

        speed.Value.ShouldBe(new Numeric(42));
    }

    [Fact]
    public void IsConfigurable_OnlyOnceTheProfileHasASetting()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        configuration.IsConfigurable.ShouldBeFalse();

        // Text alone gives users nothing to change
        AddSetting(configuration, new ConfigurationTextItem {Text = "Pick your colors"});
        configuration.IsConfigurable.ShouldBeFalse();

        AddSpeedSetting(configuration, 42);
        configuration.IsConfigurable.ShouldBeTrue();
    }

    private static ConfigurationNumericItem AddSpeedSetting(ProfileConfiguration configuration, float defaultValue)
    {
        ConfigurationNumericItem speed = new() {Name = "Speed", DefaultValue = defaultValue};
        speed.ResetToDefault();
        AddSetting(configuration, speed);
        return speed;
    }

    [Fact]
    public void GetItemUsages_FindsTheScriptsThatReadASetting()
    {
        TestNodeProvider nodes = EnableFeature(new TestNodeProvider());
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 42);
        ConfigurationNumericItem unused = AddSpeedSetting(configuration, 10);

        nodes.AddNode<TestProfileSettingNode>(configuration.ActivationCondition).Storage = speed.Id;

        configuration.GetItemUsages(speed).ShouldHaveSingleItem().ShouldBe(new ConfigurationItemUsage(null, "Activation condition"));
        configuration.GetItemUsages(unused).ShouldBeEmpty();
    }

    [Fact]
    public void ASettingThatDependsOnAToggle_OnlyAppliesWhileTheToggleIsOn()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationBooleanItem ripples = new() {Name = "Ripples", DefaultValue = true};
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White};
        AddSetting(configuration, ripples, rippleColor);
        configuration.ResetConfigurationToDefaults();

        rippleColor.DependsOnId = ripples.Id;
        rippleColor.DependsOnValue = ripples.GetChoices()[0].Value;

        configuration.IsItemEnabled(rippleColor).ShouldBeTrue();
        ripples.Value = false;
        configuration.IsItemEnabled(rippleColor).ShouldBeFalse();
    }

    [Fact]
    public void ASettingThatDependsOnAChoice_OnlyAppliesForThatOption()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationStringItem mode = new() {Name = "Mode"};
        mode.DropdownValues.Add(new ConfigurationDropdownValue<string> {DisplayName = "Calm", Value = "calm"});
        mode.DropdownValues.Add(new ConfigurationDropdownValue<string> {DisplayName = "Wild", Value = "wild"});
        mode.DefaultValue = "calm";
        ConfigurationNumericItem speed = new() {Name = "Speed", DefaultValue = 50};
        AddSetting(configuration, mode, speed);
        configuration.ResetConfigurationToDefaults();
        speed.DependsOnId = mode.Id;
        speed.DependsOnValue = mode.GetChoices().Single(c => c.Name == "Wild").Value;

        configuration.IsItemEnabled(speed).ShouldBeFalse();
        mode.Value = "wild";
        configuration.IsItemEnabled(speed).ShouldBeTrue();
    }

    [Fact]
    public void ASettingThatDependsOnASettingThatDoesNotApply_DoesNotApplyEither()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationBooleanItem effects = new() {Name = "Effects", DefaultValue = false};
        ConfigurationBooleanItem ripples = new() {Name = "Ripples", DefaultValue = true};
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White};
        AddSetting(configuration, effects, ripples, rippleColor);
        configuration.ResetConfigurationToDefaults();
        ripples.DependsOnId = effects.Id;
        ripples.DependsOnValue = effects.GetChoices()[0].Value;
        rippleColor.DependsOnId = ripples.Id;
        rippleColor.DependsOnValue = ripples.GetChoices()[0].Value;

        configuration.IsItemEnabled(rippleColor).ShouldBeFalse();
    }

    [Fact]
    public void ASettingThatDependsOnARemovedSetting_Applies()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White, DependsOnId = Guid.NewGuid(), DependsOnValue = "true"};
        AddSetting(configuration, rippleColor);

        configuration.IsItemEnabled(rippleColor).ShouldBeTrue();
    }

    [Fact]
    public void WhatASettingDependsOn_IsSaved()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationBooleanItem ripples = new() {Name = "Ripples", DefaultValue = true};
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White};
        AddSetting(configuration, ripples, rippleColor);
        rippleColor.DependsOnId = ripples.Id;
        rippleColor.DependsOnValue = ripples.GetChoices()[0].Value;
        ProfileService.SaveProfileCategory(General);

        ConfigurationSKColorItem loaded = LoadAgain(configuration).ConfigurationInputItems.OfType<ConfigurationSKColorItem>().Single();

        loaded.DependsOnId.ShouldBe(ripples.Id);
        loaded.DependsOnValue.ShouldBe("true");
    }

    [Fact]
    public void ASectionThatDependsOnAToggle_OnlyAppliesWhileTheToggleIsOn()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationBooleanItem ripples = new() {Name = "Ripples", DefaultValue = true};
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White};
        AddSetting(configuration, ripples);
        AddSetting(configuration, rippleColor);
        configuration.ResetConfigurationToDefaults();
        ConfigurationSection rippleSection = configuration.ConfigurationSections[1];
        rippleSection.DependsOnId = ripples.Id;
        rippleSection.DependsOnValue = ripples.GetChoices()[0].Value;

        configuration.IsSectionEnabled(rippleSection).ShouldBeTrue();
        configuration.IsItemEnabled(rippleColor).ShouldBeTrue();
        ripples.Value = false;
        configuration.IsSectionEnabled(rippleSection).ShouldBeFalse();
        configuration.IsItemEnabled(rippleColor).ShouldBeFalse();
    }

    [Fact]
    public void TheSettingASectionDependsOn_KeepsApplyingInsideThatSection()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationBooleanItem ripples = new() {Name = "Ripples", DefaultValue = false};
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White};
        AddSetting(configuration, ripples, rippleColor);
        configuration.ResetConfigurationToDefaults();
        ConfigurationSection section = configuration.ConfigurationSections[0];
        section.DependsOnId = ripples.Id;
        section.DependsOnValue = ripples.GetChoices()[0].Value;

        configuration.IsSectionEnabled(section).ShouldBeFalse();
        configuration.IsItemEnabled(ripples).ShouldBeTrue();
        configuration.IsItemEnabled(rippleColor).ShouldBeFalse();
    }

    [Fact]
    public void ASectionThatDependsOnASettingThatDoesNotApply_DoesNotApplyEither()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationBooleanItem effects = new() {Name = "Effects", DefaultValue = false};
        ConfigurationBooleanItem ripples = new() {Name = "Ripples", DefaultValue = true};
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White};
        AddSetting(configuration, effects, ripples);
        AddSetting(configuration, rippleColor);
        configuration.ResetConfigurationToDefaults();
        ripples.DependsOnId = effects.Id;
        ripples.DependsOnValue = effects.GetChoices()[0].Value;
        ConfigurationSection rippleSection = configuration.ConfigurationSections[1];
        rippleSection.DependsOnId = ripples.Id;
        rippleSection.DependsOnValue = ripples.GetChoices()[0].Value;

        configuration.IsSectionEnabled(rippleSection).ShouldBeFalse();
        configuration.IsItemEnabled(rippleColor).ShouldBeFalse();
    }

    [Fact]
    public void ASectionThatDependsOnARemovedSetting_Applies()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White};
        AddSetting(configuration, rippleColor);
        ConfigurationSection section = configuration.ConfigurationSections[0];
        section.DependsOnId = Guid.NewGuid();
        section.DependsOnValue = "true";

        configuration.IsSectionEnabled(section).ShouldBeTrue();
        configuration.IsItemEnabled(rippleColor).ShouldBeTrue();
    }

    [Fact]
    public void SectionsThatDependOnEachOther_StillGetAnAnswer()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationBooleanItem first = new() {Name = "First", DefaultValue = true};
        ConfigurationBooleanItem second = new() {Name = "Second", DefaultValue = true};
        AddSetting(configuration, first);
        AddSetting(configuration, second);
        configuration.ResetConfigurationToDefaults();
        configuration.ConfigurationSections[0].DependsOnId = second.Id;
        configuration.ConfigurationSections[0].DependsOnValue = "true";
        configuration.ConfigurationSections[1].DependsOnId = first.Id;
        configuration.ConfigurationSections[1].DependsOnValue = "true";

        configuration.IsItemEnabled(first).ShouldBeTrue();
        configuration.IsSectionEnabled(configuration.ConfigurationSections[1]).ShouldBeTrue();
        second.Value = false;
        configuration.IsItemEnabled(first).ShouldBeFalse();
    }

    [Fact]
    public void WhatASectionDependsOn_IsSaved()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationBooleanItem ripples = new() {Name = "Ripples", DefaultValue = true};
        ConfigurationSKColorItem rippleColor = new() {Name = "Ripple color", DefaultValue = SKColors.White};
        AddSetting(configuration, ripples);
        AddSetting(configuration, rippleColor);
        configuration.ConfigurationSections[1].DependsOnId = ripples.Id;
        configuration.ConfigurationSections[1].DependsOnValue = ripples.GetChoices()[0].Value;
        ProfileService.SaveProfileCategory(General);

        ConfigurationSection loaded = LoadAgain(configuration).ConfigurationSections[1];

        loaded.DependsOnId.ShouldBe(ripples.Id);
        loaded.DependsOnValue.ShouldBe("true");
    }

    [Fact]
    public void TheStepAndUnitOfANumber_AreSaved()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 40);
        speed.Step = new Numeric(5);
        speed.Unit = "%";
        ProfileService.SaveProfileCategory(General);

        ConfigurationNumericItem loaded = LoadAgain(configuration).ConfigurationInputItems.OfType<ConfigurationNumericItem>().Single();

        loaded.Step.ShouldBe(new Numeric(5));
        loaded.Unit.ShouldBe("%");
    }

    [Theory]
    [InlineData(null, "40")]
    [InlineData("%", "40%")]
    [InlineData("ms", "40 ms")]
    public void FormatValue_PutsTheUnitAfterTheNumber(string? unit, string expected)
    {
        ConfigurationNumericItem speed = new() {Name = "Speed", Unit = unit};

        speed.FormatValue(new Numeric(40)).ShouldBe(expected);
    }

    [Fact]
    public void RestoringCapturedValues_UndoesAReset()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationNumericItem speed = AddSpeedSetting(configuration, 42);
        ConfigurationZoneItem zone = new() {Name = "Zone"};
        AddSetting(configuration, zone);
        speed.Value = new Numeric(60);
        zone.Value = new ZoneLedSelection {Devices = {["keyboard"] = ["Keyboard_W"]}};
        IReadOnlyDictionary<Guid, string?> captured = configuration.CaptureConfigurationValues();
        configuration.ResetConfigurationToDefaults();

        configuration.RestoreConfigurationValues(captured);

        speed.Value.ShouldBe(new Numeric(60));
        zone.Value.ShouldNotBeNull();
        zone.Value.Devices["keyboard"].ShouldBe(["Keyboard_W"]);
    }

    [Fact]
    public void Zones_EachGetTheirOwnColor_AndKeepItWhenReordered()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationZoneItem first = new() {Name = "First"};
        ConfigurationZoneItem second = new() {Name = "Second"};
        AddSetting(configuration, first, second);
        int? firstColor = first.ColorIndex;

        configuration.ConfigurationSections.Single().Items.Move(0, 1);

        firstColor.ShouldNotBeNull();
        second.ColorIndex.ShouldNotBe(firstColor);
        first.ColorIndex.ShouldBe(firstColor);
    }

    [Fact]
    public void ADuplicatedZone_GetsAColorOfItsOwn()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationZoneItem zone = new() {Name = "Zone"};
        AddSetting(configuration, zone);

        ConfigurationZoneItem copy = (ConfigurationZoneItem) configuration.ConfigurationSections.Single().DuplicateItem(zone);

        copy.ColorIndex.ShouldNotBe(zone.ColorIndex);
    }

    [Fact]
    public void TheColorOfAZone_IsSaved()
    {
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube");
        ConfigurationZoneItem first = new() {Name = "First"};
        ConfigurationZoneItem second = new() {Name = "Second"};
        AddSetting(configuration, first, second);
        configuration.ConfigurationSections.Single().Items.Remove(first);
        ProfileService.SaveProfileCategory(General);

        LoadAgain(configuration).ConfigurationZoneItems.Single().ColorIndex.ShouldBe(second.ColorIndex);
    }

    private static void AddSetting(ProfileConfiguration configuration, params IConfigurationItem[] items)
    {
        ConfigurationSection section = new(configuration) {Name = "Settings"};
        foreach (IConfigurationItem item in items)
            section.Items.Add(item);
        configuration.ConfigurationSections.Add(section);
    }

    private ProfileConfiguration LoadAgain(ProfileConfiguration configuration)
    {
        return CreateNewProfileService().ProfileCategories.SelectMany(c => c.ProfileConfigurations).Single(c => c.ProfileId == configuration.ProfileId);
    }
}
