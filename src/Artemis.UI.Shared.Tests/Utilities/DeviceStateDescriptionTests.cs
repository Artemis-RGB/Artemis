using Artemis.Core;
using Artemis.UI.Shared.Utilities;
using RGB.NET.Core;

namespace Artemis.UI.Shared.Tests.Utilities;

public class DeviceStateDescriptionTests
{
    public static TheoryData<ArtemisDeviceState, ConnectionChangeReason?> NotConnected()
    {
        TheoryData<ArtemisDeviceState, ConnectionChangeReason?> data = new();
        foreach (ArtemisDeviceState state in Enum.GetValues<ArtemisDeviceState>().Where(s => s != ArtemisDeviceState.Connected))
        {
            data.Add(state, null);
            foreach (ConnectionChangeReason reason in Enum.GetValues<ConnectionChangeReason>())
                data.Add(state, reason);
        }

        return data;
    }

    [Fact]
    public void ConnectedDevices_AreNotDescribed()
    {
        DeviceStateDescription.For(ArtemisDeviceState.Connected, null).ShouldBeNull();
        foreach (ConnectionChangeReason reason in Enum.GetValues<ConnectionChangeReason>())
            DeviceStateDescription.For(ArtemisDeviceState.Connected, reason, "Error").ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(NotConnected))]
    public void DevicesThatAreNotConnected_HaveALabelAndADescription(ArtemisDeviceState state, ConnectionChangeReason? reason)
    {
        DeviceStateDescription description = DeviceStateDescription.For(state, reason).ShouldNotBeNull();

        description.Label.ShouldNotBeNullOrWhiteSpace();
        description.Description.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(ArtemisDeviceState.Disconnected, ConnectionChangeReason.Departed, "Disconnected")]
    [InlineData(ArtemisDeviceState.Disconnected, ConnectionChangeReason.WriteFailures, "Not responding")]
    [InlineData(ArtemisDeviceState.Disconnected, ConnectionChangeReason.SessionLost, "Connection lost")]
    [InlineData(ArtemisDeviceState.Suspended, ConnectionChangeReason.ControlReleased, "Released")]
    [InlineData(ArtemisDeviceState.Offline, ConnectionChangeReason.Removed, "Offline")]
    public void Label_SaysWhatHappened(ArtemisDeviceState state, ConnectionChangeReason reason, string label)
    {
        DeviceStateDescription.For(state, reason).ShouldNotBeNull().Label.ShouldBe(label);
    }

    [Fact]
    public void Description_EndsWithTheError()
    {
        DeviceStateDescription description = DeviceStateDescription.For(ArtemisDeviceState.Disconnected, ConnectionChangeReason.WriteFailures, "The device timed out").ShouldNotBeNull();

        description.Description.ShouldStartWith(DeviceStateDescription.For(ArtemisDeviceState.Disconnected, ConnectionChangeReason.WriteFailures)!.Description);
        description.Description.ShouldEndWith("Error: The device timed out");
    }
}
