using System.Reflection;
using System.Runtime.Loader;
using Artemis.Core.Services;

namespace Artemis.Core.Tests.Services;

public class SharedAssemblyResolverTests
{
    [Fact]
    public void RegisterSharedAssemblyResolver_RegistersOncePerContext()
    {
        AssemblyLoadContext context = new("Resolver test", isCollectible: true);
        try
        {
            PluginManagementService.RegisterSharedAssemblyResolver(context).ShouldBeTrue();
            PluginManagementService.RegisterSharedAssemblyResolver(context).ShouldBeFalse();
            PluginManagementService.RegisterSharedAssemblyResolver(context).ShouldBeFalse();
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void RegisterSharedAssemblyResolver_RegistersSeparatelyForEachContext()
    {
        AssemblyLoadContext first = new("Resolver test 1", isCollectible: true);
        AssemblyLoadContext second = new("Resolver test 2", isCollectible: true);
        try
        {
            PluginManagementService.RegisterSharedAssemblyResolver(first).ShouldBeTrue();
            PluginManagementService.RegisterSharedAssemblyResolver(second).ShouldBeTrue();
        }
        finally
        {
            first.Unload();
            second.Unload();
        }
    }

    [Fact]
    public void ResolveLoadedAssembly_ReturnsTheLoadedAssemblyForTheSameVersion()
    {
        Assembly core = typeof(Profile).Assembly;
        AssemblyName requested = new(core.GetName().Name!) {Version = core.GetName().Version};

        PluginManagementService.ResolveLoadedAssembly(AssemblyLoadContext.Default, requested).ShouldBeSameAs(core);
    }

    [Fact]
    public void ResolveLoadedAssembly_ReturnsTheLoadedAssemblyForAnOlderVersion()
    {
        Assembly core = typeof(Profile).Assembly;
        AssemblyName requested = new(core.GetName().Name!) {Version = new Version(0, 0, 1, 0)};

        PluginManagementService.ResolveLoadedAssembly(AssemblyLoadContext.Default, requested).ShouldBeSameAs(core);
    }

    [Fact]
    public void ResolveLoadedAssembly_ReturnsTheLoadedAssemblyWhenNoVersionIsRequested()
    {
        Assembly core = typeof(Profile).Assembly;
        AssemblyName requested = new(core.GetName().Name!.ToUpperInvariant());

        PluginManagementService.ResolveLoadedAssembly(AssemblyLoadContext.Default, requested).ShouldBeSameAs(core);
    }

    [Fact]
    public void ResolveLoadedAssembly_ReturnsTheLoadedAssemblyForANewerVersionOfTheSameMajorVersion()
    {
        Assembly core = typeof(Profile).Assembly;
        Version loaded = core.GetName().Version!;
        AssemblyName newerMinor = new(core.GetName().Name!) {Version = new Version(loaded.Major, loaded.Minor + 1, 0, 0)};
        AssemblyName newerRevision = new(core.GetName().Name!) {Version = new Version(loaded.Major, loaded.Minor, loaded.Build, loaded.Revision + 1)};

        PluginManagementService.ResolveLoadedAssembly(AssemblyLoadContext.Default, newerMinor).ShouldBeSameAs(core);
        PluginManagementService.ResolveLoadedAssembly(AssemblyLoadContext.Default, newerRevision).ShouldBeSameAs(core);
    }

    [Fact]
    public void ResolveLoadedAssembly_ReturnsNothingForANewerMajorVersion()
    {
        Version loaded = typeof(Profile).Assembly.GetName().Version!;
        AssemblyName requested = new(typeof(Profile).Assembly.GetName().Name!) {Version = new Version(loaded.Major + 1, 0, 0, 0)};

        PluginManagementService.ResolveLoadedAssembly(AssemblyLoadContext.Default, requested).ShouldBeNull();
    }

    [Fact]
    public void ResolveLoadedAssembly_ReturnsNothingForAnAssemblyThatIsNotLoaded()
    {
        AssemblyName requested = new("Artemis.Does.Not.Exist") {Version = new Version(1, 0, 0, 0)};

        PluginManagementService.ResolveLoadedAssembly(AssemblyLoadContext.Default, requested).ShouldBeNull();
    }
}
