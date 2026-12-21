using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using RgbKeyboardLayoutType = RGB.NET.Core.KeyboardLayoutType;

namespace Artemis.Core.Tests.Models;

/// <summary>
///     The logical layout of keyboards, detected by the device provider plugin or by RGB.NET.
/// </summary>
public class ArtemisDeviceLogicalLayoutTests : IDisposable
{
    private readonly RenderHarness _harness = new();
    private readonly ArtemisDevice _keyboard;
    private readonly TestDeviceProvider _deviceProvider;

    public ArtemisDeviceLogicalLayoutTests()
    {
        // A keyboard RGB.NET can't tell the logical layout of
        _keyboard = _harness.AddDevice(TestLayouts.KeyboardAnsi);
        _deviceProvider = (TestDeviceProvider) _keyboard.DeviceProvider;
        _keyboard.LogicalLayout = "DE";
    }

    [Fact]
    public void TheLogicalLayoutRgbNetReports_IsUsedWithoutThePluginTellingIt()
    {
        ArtemisDevice keyboard = _harness.AddKeyboard(TestLayouts.KeyboardAnsi, RgbKeyboardLayoutType.ANSI, "UK");

        keyboard.LogicalLayout.ShouldBe("UK");
        keyboard.IsLogicalLayoutDetected.ShouldBeTrue();
    }

    [Fact]
    public void TheLogicalLayoutOfThePlugin_WinsOverTheOneRgbNetReports()
    {
        ArtemisDevice keyboard = _harness.AddKeyboard(TestLayouts.KeyboardAnsi, RgbKeyboardLayoutType.ANSI, "UK");
        ((TestDeviceProvider) keyboard.DeviceProvider).LogicalLayouts = _ => "US";

        keyboard.Rebind(keyboard.RgbDevice);

        keyboard.LogicalLayout.ShouldBe("US");
    }

    [Fact]
    public void ADetectedLogicalLayout_ReplacesTheStoredOne()
    {
        _deviceProvider.LogicalLayouts = _ => "US";

        _keyboard.Rebind(_keyboard.RgbDevice);

        _keyboard.LogicalLayout.ShouldBe("US");
        _keyboard.IsLogicalLayoutDetected.ShouldBeTrue();
    }

    [Fact]
    public void AKeyboardRgbNetCannotTellTheLogicalLayoutOf_KeepsTheStoredOne()
    {
        _keyboard.Rebind(_keyboard.RgbDevice);

        _keyboard.LogicalLayout.ShouldBe("DE");
        _keyboard.IsLogicalLayoutDetected.ShouldBeFalse();
    }

    [Fact]
    public void AKeyboardNeitherThePluginNorRgbNetCanTellTheLogicalLayoutOf_KeepsTheStoredOne()
    {
        _deviceProvider.LogicalLayouts = _ => null;

        _keyboard.Rebind(_keyboard.RgbDevice);

        _keyboard.LogicalLayout.ShouldBe("DE");
        _keyboard.IsLogicalLayoutDetected.ShouldBeFalse();
    }

    [Fact]
    public void IsLogicalLayoutDetected_FollowsTheLastSetup()
    {
        _deviceProvider.LogicalLayouts = _ => "US";
        _keyboard.Rebind(_keyboard.RgbDevice);
        _deviceProvider.LogicalLayouts = null;

        _keyboard.Rebind(_keyboard.RgbDevice);

        _keyboard.IsLogicalLayoutDetected.ShouldBeFalse();
        _keyboard.LogicalLayout.ShouldBe("US");
    }

    [Fact]
    public void DevicesThatArentKeyboards_NeverHaveADetectedLogicalLayout()
    {
        ArtemisDevice headset = _harness.AddDevice(TestLayouts.Headset(4));
        ((TestDeviceProvider) headset.DeviceProvider).LogicalLayouts = _ => "US";

        headset.Rebind(headset.RgbDevice);

        headset.IsLogicalLayoutDetected.ShouldBeFalse();
    }

    public void Dispose()
    {
        _harness.Dispose();
    }
}
