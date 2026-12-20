using Artemis.UI.Shared.Utilities;
using RGB.NET.Core;

namespace Artemis.UI.Shared.Tests.Utilities;

public class DeviceProviderStateDescriptionTests
{
    private static readonly ProviderProblem ServiceProblem = new(null, ProviderProblemKind.ServiceUnavailable, "Service not running");
    private static readonly ProviderProblem DeviceProblem = new(new DeviceId("Test", "Keyboard"), ProviderProblemKind.DeviceFailed, "Keyboard failed");
    private static readonly ProviderProblem OtherDeviceProblem = new(new DeviceId("Test", "Mouse"), ProviderProblemKind.DeviceFailed, "Mouse failed");

    public static TheoryData<ProviderState> NotReady()
    {
        TheoryData<ProviderState> data = new();
        foreach (ProviderState state in Enum.GetValues<ProviderState>().Where(s => s is not ProviderState.Ready and not ProviderState.Stopped))
            data.Add(state);
        return data;
    }

    [Fact]
    public void StoppedDeviceProviders_AreNotDescribed()
    {
        DeviceProviderStateDescription.For(ProviderState.Stopped, null, []).ShouldBeNull();
        DeviceProviderStateDescription.For(ProviderState.Stopped, ServiceProblem, [ServiceProblem, DeviceProblem]).ShouldBeNull();
    }

    [Fact]
    public void ReadyDeviceProviders_WithoutFailedDevices_AreNotDescribed()
    {
        DeviceProviderStateDescription.For(ProviderState.Ready, null, []).ShouldBeNull();
        // A problem of the provider itself during the start is over once it's ready
        DeviceProviderStateDescription.For(ProviderState.Ready, null, [ServiceProblem]).ShouldBeNull();
    }

    [Fact]
    public void ReadyDeviceProviders_WithFailedDevices_ListThem()
    {
        DeviceProviderStateDescription one = DeviceProviderStateDescription.For(ProviderState.Ready, null, [ServiceProblem, DeviceProblem]).ShouldNotBeNull();
        DeviceProviderStateDescription two = DeviceProviderStateDescription.For(ProviderState.Ready, null, [DeviceProblem, OtherDeviceProblem]).ShouldNotBeNull();

        one.Label.ShouldBe("1 device failed");
        one.Description.ShouldContain("Keyboard failed");
        one.Description.ShouldNotContain("Service not running");
        two.Label.ShouldBe("2 devices failed");
        two.Description.ShouldContain("Keyboard failed");
        two.Description.ShouldContain("Mouse failed");
    }

    [Theory]
    [MemberData(nameof(NotReady))]
    public void DeviceProvidersThatAreNotReady_HaveALabelAndADescription(ProviderState state)
    {
        DeviceProviderStateDescription description = DeviceProviderStateDescription.For(state, null, []).ShouldNotBeNull();

        description.Label.ShouldNotBeNullOrWhiteSpace();
        description.Description.ShouldNotBeNullOrWhiteSpace();
        description.Description.ShouldNotContain("Error:");
    }

    [Theory]
    [MemberData(nameof(NotReady))]
    public void DeviceProvidersThatAreNotReady_EndWithTheirProblem(ProviderState state)
    {
        DeviceProviderStateDescription description = DeviceProviderStateDescription.For(state, ServiceProblem, [DeviceProblem]).ShouldNotBeNull();

        description.Description.ShouldEndWith("\n\nError: Service not running");
        // Devices that failed during the start only matter once the provider is ready
        description.Description.ShouldNotContain("Keyboard failed");
    }

    [Fact]
    public void UnavailableDeviceProviders_TellATimeoutApart()
    {
        ProviderProblem timeout = new(null, ProviderProblemKind.Timeout, "Too slow");

        DeviceProviderStateDescription.For(ProviderState.Unavailable, timeout, []).ShouldNotBeNull().Label
            .ShouldNotBe(DeviceProviderStateDescription.For(ProviderState.Unavailable, ServiceProblem, []).ShouldNotBeNull().Label);
    }
}
