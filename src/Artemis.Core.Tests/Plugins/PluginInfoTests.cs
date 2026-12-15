namespace Artemis.Core.Tests.Plugins;

public class PluginInfoTests
{
    private static PluginPlatform OtherPlatform => OperatingSystem.IsWindows() ? PluginPlatform.Linux : PluginPlatform.Windows;

    [Fact]
    public void GetIncompatibilityReason_OfACompatiblePluginIsNull()
    {
        PluginInfo info = new() {Name = "Test", MinimumVersion = new Version(1, 2026, 1215, 1)};

        info.GetIncompatibilityReason("1.2026.1215.1").ShouldBeNull();
    }

    [Fact]
    public void GetIncompatibilityReason_NamesTheMinimumVersionWhenArtemisIsTooOld()
    {
        PluginInfo info = new() {Name = "Test", MinimumVersion = new Version(1, 2026, 1215, 1)};

        info.GetIncompatibilityReason("1.2026.1214.1").ShouldBe("This plugin requires Artemis v1.2026.1215.1 or later");
    }

    [Fact]
    public void GetIncompatibilityReason_NamesThePlatformsWhenTheOperatingSystemIsNotSupported()
    {
        PluginInfo info = new() {Name = "Test", Platforms = OtherPlatform};

        info.GetIncompatibilityReason("1.2026.1215.1").ShouldBe($"This plugin only supports the following operating system(s): {OtherPlatform}");
    }

    [Fact]
    public void GetIncompatibilityReason_NamesOutdatedAssembliesWhenEverythingElseMatches()
    {
        PluginInfo info = new() {Name = "Test", MinimumVersion = new Version(1, 2026, 1215, 1), AssemblyIncompatibilityReason = "Outdated"};

        info.GetIncompatibilityReason("1.2026.1215.1").ShouldBe("Outdated");
        info.GetIncompatibilityReason("1.2026.1214.1").ShouldBe("This plugin requires Artemis v1.2026.1215.1 or later");
    }

    [Fact]
    public void IncompatibilityReason_ChecksTheRunningArtemis()
    {
        PluginInfo compatible = new() {Name = "Test"};
        PluginInfo incompatible = new() {Name = "Test", Platforms = OtherPlatform};

        compatible.IncompatibilityReason.ShouldBeNull();
        compatible.IsCompatible.ShouldBeTrue();
        incompatible.IncompatibilityReason.ShouldBe(incompatible.GetIncompatibilityReason(Constants.CurrentVersion));
        incompatible.IsCompatible.ShouldBeFalse();
    }

    [Fact]
    public void GetIncompatibilityReason_PrefersThePlatformOverTheVersion()
    {
        PluginInfo info = new() {Name = "Test", Platforms = OtherPlatform, MinimumVersion = new Version(1, 2026, 1215, 1)};

        info.GetIncompatibilityReason("1.2026.1214.1").ShouldStartWith("This plugin only supports");
    }
}
