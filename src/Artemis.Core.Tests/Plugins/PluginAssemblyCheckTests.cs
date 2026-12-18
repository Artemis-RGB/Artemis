using System.IO.Compression;
using Artemis.Core.Tests.Infrastructure.Plugins;

namespace Artemis.Core.Tests.Plugins;

public class PluginAssemblyCheckTests : IDisposable
{
    private static readonly Version RgbNet3 = new(0, 0, 1, 0);
    private static readonly Version RgbNet4 = new(4, 0, 0, 0);

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("Artemis.Core.Tests-");

    public void Dispose()
    {
        _directory.Delete(true);
    }

    #region References

    [Theory]
    [InlineData("RGB.NET.Core")]
    [InlineData("RGB.NET.Layout")]
    [InlineData("RGB.NET.Devices.Corsair")]
    public void Reference_ToRgbNet3_IsOutdated(string name)
    {
        string? reason = Check("Plugin.dll", TestAssemblyBuilder.Referencing((name, RgbNet3)));

        reason.ShouldBe($"This plugin was built for an older version of Artemis: Plugin.dll uses an older version of {name}");
    }

    [Theory]
    [InlineData("RGB.NET.Core")]
    [InlineData("RGB.NET.Layout")]
    [InlineData("RGB.NET.Devices.Corsair")]
    public void Reference_ToRgbNet4_IsFine(string name)
    {
        Check("Plugin.dll", TestAssemblyBuilder.Referencing((name, RgbNet4))).ShouldBeNull();
    }

    [Theory]
    [InlineData("0.0.1.0")]
    [InlineData("4.0.0.0")]
    public void Reference_ToRgbNetPresets_IsOutdatedWhateverItsVersion(string version)
    {
        string? reason = Check("Plugin.dll", TestAssemblyBuilder.Referencing(("RGB.NET.Presets", Version.Parse(version))));

        reason.ShouldBe("This plugin was built for an older version of Artemis: Plugin.dll uses RGB.NET.Presets, which Artemis no longer includes");
    }

    [Theory]
    [InlineData("ScreenCapture.NET")]
    [InlineData("ScreenCapture.NET.DX11")]
    public void Reference_ToScreenCaptureNet3_IsOutdated(string name)
    {
        string? reason = Check("Plugin.dll", TestAssemblyBuilder.Referencing((name, new Version(3, 0, 0, 0))));

        reason.ShouldBe($"This plugin was built for an older version of Artemis: Plugin.dll uses an older version of {name}");
    }

    [Fact]
    public void Reference_ToScreenCaptureNet4_IsFine()
    {
        Check("Plugin.dll", TestAssemblyBuilder.Referencing(("ScreenCapture.NET", new Version(4, 0, 0, 0)))).ShouldBeNull();
    }

    [Fact]
    public void Reference_ToHpph_IsFine_BecauseEveryHpphVersionHasTheSameAssemblyVersion()
    {
        Check("Plugin.dll", TestAssemblyBuilder.Referencing(("HPPH", new Version(0, 0, 1, 0)))).ShouldBeNull();
    }

    [Fact]
    public void Reference_ToOtherLibraries_IsFine()
    {
        Check("Plugin.dll", TestAssemblyBuilder.Referencing(("SkiaSharp", new Version(2, 88, 0, 0)), ("RGB.NETWORK", new Version(1, 0, 0, 0)))).ShouldBeNull();
    }

    #endregion

    #region Shipped HPPH

    [Theory]
    [InlineData("HPPH")]
    [InlineData("HPPH.SkiaSharp")]
    public void ShippedHpph1_IsOutdated(string name)
    {
        string? reason = Check($"{name}.dll", TestAssemblyBuilder.Build(name, "1.0.0+6c9c7ef832df318ddb5babd1e97c1d88d8d46d15"));

        reason.ShouldBe($"This plugin was built for an older version of Artemis: it comes with {name} 1.0.0, which Artemis can't use");
    }

    [Fact]
    public void ShippedHpph2_IsFine()
    {
        Check("HPPH.dll", TestAssemblyBuilder.Build("HPPH", "2.0.0+b38c48f8aa842c8f8c475cc4a7286c1384360bee")).ShouldBeNull();
    }

    [Fact]
    public void ShippedHpph_WithoutAnInformationalVersion_IsFine()
    {
        Check("HPPH.dll", TestAssemblyBuilder.Build("HPPH")).ShouldBeNull();
    }

    #endregion

    #region Files

    [Fact]
    public void NativeLibraries_AreSkipped()
    {
        Check("native.dll", "MZ not really a library"u8.ToArray()).ShouldBeNull();
        Check("empty.dll", []).ShouldBeNull();
    }

    [Fact]
    public void Directory_FindsAssembliesInSubdirectories()
    {
        Write("Plugin.dll", TestAssemblyBuilder.Referencing(("RGB.NET.Core", RgbNet4)));
        Write("runtimes/win/lib/net10.0/Outdated.dll", TestAssemblyBuilder.Referencing(("RGB.NET.Core", RgbNet3)));

        PluginAssemblyCheck.GetIncompatibilityReason(_directory).ShouldBe("This plugin was built for an older version of Artemis: Outdated.dll uses an older version of RGB.NET.Core");
    }

    [Fact]
    public void Directory_WithUpToDateAssemblies_IsFine()
    {
        Write("Plugin.dll", TestAssemblyBuilder.Referencing(("RGB.NET.Core", RgbNet4)));
        Write("HPPH.dll", TestAssemblyBuilder.Build("HPPH", "2.0.0"));
        Write("plugin.json", "{}"u8.ToArray());

        PluginAssemblyCheck.GetIncompatibilityReason(_directory).ShouldBeNull();
    }

    [Fact]
    public void Archive_OnlyChecksAssembliesBelowThePluginFolder()
    {
        using MemoryStream stream = new();
        using (ZipArchive writer = new(stream, ZipArchiveMode.Create, true))
        {
            AddEntry(writer, "Other/Outdated.dll", TestAssemblyBuilder.Referencing(("RGB.NET.Core", RgbNet3)));
            AddEntry(writer, "Plugin/Plugin.dll", TestAssemblyBuilder.Referencing(("RGB.NET.Core", RgbNet4)));
        }

        stream.Position = 0;
        using ZipArchive archive = new(stream, ZipArchiveMode.Read);

        PluginAssemblyCheck.GetIncompatibilityReason(archive, "Plugin/").ShouldBeNull();
        PluginAssemblyCheck.GetIncompatibilityReason(archive, "").ShouldBe("This plugin was built for an older version of Artemis: Outdated.dll uses an older version of RGB.NET.Core");
    }

    #endregion

    private static string? Check(string fileName, byte[] content)
    {
        using MemoryStream stream = new(content);
        return PluginAssemblyCheck.GetIncompatibilityReason(fileName, stream);
    }

    private void Write(string relativePath, byte[] content)
    {
        string path = Path.Combine(_directory.FullName, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    private static void AddEntry(ZipArchive archive, string name, byte[] content)
    {
        using Stream entry = archive.CreateEntry(name).Open();
        entry.Write(content);
    }
}
