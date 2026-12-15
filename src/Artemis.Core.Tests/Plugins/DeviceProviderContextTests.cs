using Artemis.Core.DeviceProviders;
using Microsoft.Extensions.Logging.Abstractions;
using RGB.NET.Core;

namespace Artemis.Core.Tests.Plugins;

public class DeviceProviderContextTests
{
    private static readonly DirectoryInfo PluginDirectory = new(Path.Combine(AppContext.BaseDirectory, "Plugin"));

    private readonly DeviceProviderContext _context = new(NullLoggerFactory.Instance, TimeProvider.System, PluginDirectory);

    [Fact]
    public void Configure_SetsTheTimeProviderAndStartTimeout()
    {
        RGBDeviceProviderOptions options = _context.Configure(new RGBDeviceProviderOptions {TimeProvider = null!, StartTimeout = TimeSpan.FromSeconds(30)});

        options.TimeProvider.ShouldBeSameAs(TimeProvider.System);
        options.StartTimeout.ShouldBe(TimeSpan.FromSeconds(8));
        options.StartTimeout.ShouldBe(DeviceProviderContext.DefaultStartTimeout);
    }

    [Fact]
    public void Configure_LooksForNativeSdksInThePluginFolderFirst()
    {
        NativeSdkProviderOptions options = new() {LibrarySearchPaths = ["C:/SDK"]};

        _context.Configure(options);
        _context.Configure(options);

        options.LibrarySearchPaths.ShouldBe([PluginDirectory.FullName, "C:/SDK"]);
    }

    [Fact]
    public void Configure_ReplacesMissingSearchPaths()
    {
        NativeSdkProviderOptions options = new() {LibrarySearchPaths = null!};

        _context.Configure(options);

        options.LibrarySearchPaths.ShouldBe([PluginDirectory.FullName]);
    }
}
