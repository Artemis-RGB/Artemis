using Artemis.Core.Tests.Infrastructure.Plugins.Nodes;
using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Core.Tests.Infrastructure.VisualScripting;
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
