using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure.Plugins;
using Artemis.Core.Tests.Infrastructure.Services;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Loading plugins that can't be used. Only plugins that are refused before their assembly is loaded are tested here,
///     anything further works on the real plugins folder.
/// </summary>
public class PluginLoadingTests : IDisposable
{
    private static PluginPlatform OtherPlatform => OperatingSystem.IsWindows() ? PluginPlatform.Linux : PluginPlatform.Windows;
    private static PluginPlatform CurrentPlatform => OperatingSystem.IsWindows() ? PluginPlatform.Windows : PluginPlatform.Linux;

    private readonly ServiceHarness _services = new();
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("Artemis.Core.Tests-");

    [Fact]
    public void LoadPlugin_OfAnIncompatiblePlugin_ListsItWithTheReason()
    {
        IPluginManagementService pluginManagementService = _services.Resolve<IPluginManagementService>();
        PluginInfo written = WritePluginInfo(OtherPlatform);

        Plugin? plugin = pluginManagementService.LoadPlugin(_directory);

        plugin.ShouldBeNull();
        PluginInfo listed = pluginManagementService.GetAllPluginInfo().ShouldHaveSingleItem();
        listed.Guid.ShouldBe(written.Guid);
        listed.Plugin.ShouldBeNull();
        listed.IsCompatible.ShouldBeFalse();
        listed.IncompatibilityReason.ShouldBe($"This plugin only supports the following operating system(s): {OtherPlatform}");
    }

    [Fact]
    public void LoadPlugin_OfAnIncompatiblePluginTwice_ListsItOnce()
    {
        IPluginManagementService pluginManagementService = _services.Resolve<IPluginManagementService>();
        WritePluginInfo(OtherPlatform);

        pluginManagementService.LoadPlugin(_directory);
        pluginManagementService.LoadPlugin(_directory);

        pluginManagementService.GetAllPluginInfo().ShouldHaveSingleItem();
    }

    [Fact]
    public void LoadPlugin_OfAPluginBuiltForRgbNet3_ListsItWithTheReason()
    {
        IPluginManagementService pluginManagementService = _services.Resolve<IPluginManagementService>();
        PluginInfo written = WritePluginInfo(CurrentPlatform);
        File.WriteAllBytes(Path.Combine(_directory.FullName, written.Main), TestAssemblyBuilder.Referencing(("RGB.NET.Core", new Version(0, 0, 1, 0))));

        Plugin? plugin = pluginManagementService.LoadPlugin(_directory);

        plugin.ShouldBeNull();
        PluginInfo listed = pluginManagementService.GetAllPluginInfo().ShouldHaveSingleItem();
        listed.Guid.ShouldBe(written.Guid);
        listed.IsCompatible.ShouldBeFalse();
        listed.IncompatibilityReason.ShouldBe("This plugin was built for an older version of Artemis: Incompatible.dll uses an older version of RGB.NET.Core");
    }

    [Fact]
    public void ReadPluginInfo_ChecksTheAssemblies()
    {
        IPluginManagementService pluginManagementService = _services.Resolve<IPluginManagementService>();
        PluginInfo written = WritePluginInfo(CurrentPlatform);
        File.WriteAllBytes(Path.Combine(_directory.FullName, "HPPH.dll"), TestAssemblyBuilder.Build("HPPH", "1.0.0"));

        PluginInfo read = pluginManagementService.ReadPluginInfo(_directory);

        read.Guid.ShouldBe(written.Guid);
        read.IncompatibilityReason.ShouldBe("This plugin was built for an older version of Artemis: it comes with HPPH 1.0.0, which Artemis can't use");
        pluginManagementService.GetAllPluginInfo().ShouldBeEmpty();
    }

    public void Dispose()
    {
        _services.Dispose();
        _directory.Delete(true);
    }

    private PluginInfo WritePluginInfo(PluginPlatform platforms)
    {
        PluginInfo info = new() {Guid = Guid.NewGuid(), Name = "Incompatible test plugin", Version = "1.0.0", Main = "Incompatible.dll", Platforms = platforms};
        File.WriteAllText(Path.Combine(_directory.FullName, "plugin.json"), CoreJson.Serialize(info));
        return info;
    }
}
