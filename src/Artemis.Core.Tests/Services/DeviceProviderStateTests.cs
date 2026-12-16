using System.Net.Sockets;
using Artemis.Core.DeviceProviders;
using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     The state and problems of device providers, and which problems fail enabling them
/// </summary>
public class DeviceProviderStateTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();

    public static TheoryData<string, ProviderProblemKind> PersistentProblems => new()
    {
        {nameof(DllNotFoundException), ProviderProblemKind.SdkNotFound},
        {nameof(UnauthorizedAccessException), ProviderProblemKind.AccessDenied},
        {nameof(ProviderProblemKind.InvalidConfiguration), ProviderProblemKind.InvalidConfiguration}
    };

    public static TheoryData<string, ProviderProblemKind> TemporaryProblems => new()
    {
        {nameof(SocketException), ProviderProblemKind.ServiceUnavailable},
        {nameof(TimeoutException), ProviderProblemKind.Timeout},
        {nameof(InvalidOperationException), ProviderProblemKind.Other}
    };

    [Fact]
    public void ADisabledDeviceProvider_IsStoppedWithoutAProblem()
    {
        TestDeviceProvider provider = new();

        provider.State.ShouldBe(ProviderState.Stopped);
        provider.Problem.ShouldBeNull();
        provider.StartProblems.ShouldBeEmpty();
    }

    [Fact]
    public void EnablingADeviceProvider_MakesItReady()
    {
        TestDeviceProvider provider = new();
        List<(object? Sender, ProviderState State)> changes = [];
        provider.StateChanged += (sender, e) => changes.Add((sender, e.NewState));

        AddDeviceProvider(provider, TestLayouts.KeyboardAnsi);

        provider.State.ShouldBe(ProviderState.Ready);
        provider.Problem.ShouldBeNull();
        provider.StartProblems.ShouldBeEmpty();
        changes.ShouldAllBe(c => c.Sender == provider);
        changes.Select(c => c.State).ShouldContain(ProviderState.Ready);
    }

    [Fact]
    public void EnablingADeviceProvider_ReportsItsStartProblemsOnceItIsReady()
    {
        TestDeviceProvider provider = new();
        List<(object? Sender, ProviderState State, int Problems)> changes = [];
        provider.StartProblemsChanged += (sender, _) => changes.Add((sender, provider.State, provider.StartProblems.Count));

        AddDeviceProvider(provider, TestLayouts.KeyboardAnsi);

        changes.ShouldHaveSingleItem().ShouldBe((provider, ProviderState.Ready, 0));
    }

    [Fact]
    public async Task RestartingADeviceProvider_ReportsItsNewStartProblems()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        List<IReadOnlyList<ProviderProblem>> changes = [];
        provider.StartProblemsChanged += (_, _) => changes.Add(provider.StartProblems);
        provider.FailNextStart = true;

        await provider.Restart();

        changes.ShouldHaveSingleItem().ShouldHaveSingleItem().Kind.ShouldBe(ProviderProblemKind.ServiceUnavailable);
        provider.StartProblems.ShouldBeSameAs(changes[0]);
    }

    [Fact]
    public void DisablingADeviceProvider_StopsIt()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        List<ProviderState> changes = [];
        provider.StateChanged += (_, e) => changes.Add(e.NewState);

        DisableFeature(provider);

        provider.State.ShouldBe(ProviderState.Stopped);
        changes.ShouldContain(ProviderState.Stopped);
    }

    [Theory]
    [MemberData(nameof(PersistentProblems))]
    public void APersistentProblem_FailsEnablingTheDeviceProvider(string exception, ProviderProblemKind kind)
    {
        FailingTestDeviceProvider provider = new(() => CreateException(exception));

        // Enabling a feature waits on a task, which wraps what it throws
        AggregateException thrown = Should.Throw<AggregateException>(() => EnableFeature(provider));

        thrown.InnerException.ShouldBeOfType<ArtemisPluginException>();
        provider.IsEnabled.ShouldBeFalse();
        provider.State.ShouldBe(ProviderState.Stopped);
        provider.StartProblems.ShouldHaveSingleItem().Kind.ShouldBe(kind);
        provider.RgbDeviceProvider.ShouldBeNull();
        Resolve<IRenderService>().Surface.Providers.ShouldBeEmpty();
        // The RGB.NET provider was disposed
        Should.Throw<ObjectDisposedException>(() => provider.LastRgbDeviceProvider!.StartAsync());
    }

    [Theory]
    [MemberData(nameof(TemporaryProblems))]
    public void ATemporaryProblem_LeavesTheDeviceProviderEnabledAndUnavailable(string exception, ProviderProblemKind kind)
    {
        FailingTestDeviceProvider provider = new(() => CreateException(exception));

        EnableFeature(provider);

        provider.IsEnabled.ShouldBeTrue();
        provider.State.ShouldBe(ProviderState.Unavailable);
        provider.Problem.ShouldNotBeNull().Kind.ShouldBe(kind);
        provider.StartProblems.ShouldHaveSingleItem().Kind.ShouldBe(kind);
        Devices.Devices.ShouldBeEmpty();
    }

    [Fact]
    public void AnUnavailableDeviceProvider_BecomesReadyAndAddsItsDevicesWhenItCanConnect()
    {
        TestDeviceProvider provider = new() {FailNextStart = true};
        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.KeyboardAnsi));
        EnableFeature(provider);
        provider.State.ShouldBe(ProviderState.Unavailable);
        provider.Problem.ShouldNotBeNull().Kind.ShouldBe(ProviderProblemKind.ServiceUnavailable);

        ((DebugDeviceProvider) provider.RgbDeviceProvider!).SimulateSessionRestored();

        // RGB.NET retries after a second
        Wait.Until(() => provider.State == ProviderState.Ready, Timeout).ShouldBeTrue();
        provider.Problem.ShouldBeNull();
        // The provider is ready once its session is connected, the devices follow from the enumeration after that
        Wait.Until(() => provider.RgbDeviceProvider!.Devices.Length == 1, Timeout).ShouldBeTrue();
        IRGBDevice rgbDevice = provider.RgbDeviceProvider!.Devices.ShouldHaveSingleItem();
        Wait.Until(() => Devices.Devices.Count == 1, Timeout).ShouldBeTrue();
        Devices.Devices.ShouldHaveSingleItem().RgbDevice.ShouldBeSameAs(rgbDevice);
    }

    [Fact]
    public void FailsDeviceProvider_OnlyForProblemsOfTheProviderItself()
    {
        DeviceId device = new("Test", "Device");

        DeviceService.FailsDeviceProvider(new ProviderProblem(null, ProviderProblemKind.AccessDenied, "Denied")).ShouldBeTrue();
        DeviceService.FailsDeviceProvider(new ProviderProblem(device, ProviderProblemKind.AccessDenied, "Denied")).ShouldBeFalse();
        DeviceService.FailsDeviceProvider(new ProviderProblem(device, ProviderProblemKind.DeviceFailed, "Failed")).ShouldBeFalse();
    }

    private static Exception CreateException(string name)
    {
        return name switch
        {
            nameof(DllNotFoundException) => new DllNotFoundException("No SDK"),
            nameof(UnauthorizedAccessException) => new UnauthorizedAccessException("Denied"),
            nameof(ProviderProblemKind.InvalidConfiguration) => new RGBDeviceException("Invalid") {Kind = ProviderProblemKind.InvalidConfiguration},
            nameof(SocketException) => new SocketException(10061),
            nameof(TimeoutException) => new TimeoutException("Too slow"),
            _ => new InvalidOperationException("Something else")
        };
    }
}
