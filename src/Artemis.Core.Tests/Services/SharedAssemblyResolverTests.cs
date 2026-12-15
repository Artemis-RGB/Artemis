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
    public void ResolveLoadedAssemblyIgnoringVersion_ReturnsTheLoadedAssemblyWhateverVersionIsRequested()
    {
        Assembly core = typeof(Profile).Assembly;
        AssemblyName requested = new(core.GetName().Name!) {Version = new Version(99, 0, 0, 0)};

        PluginManagementService.ResolveLoadedAssemblyIgnoringVersion(AssemblyLoadContext.Default, requested).ShouldBeSameAs(core);
    }

    [Fact]
    public void ResolveLoadedAssemblyIgnoringVersion_ReturnsNothingForAnAssemblyThatIsNotLoaded()
    {
        AssemblyName requested = new("Artemis.Does.Not.Exist") {Version = new Version(1, 0, 0, 0)};

        PluginManagementService.ResolveLoadedAssemblyIgnoringVersion(AssemblyLoadContext.Default, requested).ShouldBeNull();
    }
}
