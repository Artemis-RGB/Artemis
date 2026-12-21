using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using KeyboardLayoutType = Artemis.Core.KeyboardLayoutType;
using RgbKeyboardLayoutType = RGB.NET.Core.KeyboardLayoutType;

namespace Artemis.Core.Tests.Models;

/// <summary>
///     The physical layout of keyboards, detected by the device provider plugin or by RGB.NET, or selected by the user.
/// </summary>
public class ArtemisDevicePhysicalLayoutTests : IDisposable
{
    private readonly RenderHarness _harness = new();

    [Fact]
    public void ThePhysicalLayoutRgbNetReports_ReplacesTheStoredOne()
    {
        ArtemisDevice keyboard = _harness.AddKeyboard(TestLayouts.KeyboardAnsi, RgbKeyboardLayoutType.ISO, null);
        keyboard.PhysicalLayout = KeyboardLayoutType.ANSI;

        keyboard.Rebind(keyboard.RgbDevice);

        keyboard.PhysicalLayout.ShouldBe(KeyboardLayoutType.ISO);
        keyboard.IsPhysicalLayoutDetected.ShouldBeTrue();
    }

    [Fact]
    public void ThePhysicalLayoutOfThePlugin_WinsOverTheOneRgbNetReports()
    {
        ArtemisDevice keyboard = _harness.AddKeyboard(TestLayouts.KeyboardAnsi, RgbKeyboardLayoutType.ISO, null);
        ((TestDeviceProvider) keyboard.DeviceProvider).PhysicalLayouts = _ => KeyboardLayoutType.ANSI;

        keyboard.Rebind(keyboard.RgbDevice);

        keyboard.PhysicalLayout.ShouldBe(KeyboardLayoutType.ANSI);
    }

    [Fact]
    public void AKeyboardThatReportsAnUnknownPhysicalLayout_KeepsTheStoredOne()
    {
        // Like a Corsair or Wooting keyboard whose SDK reports a layout RGB.NET doesn't know, while it knows the logical layout
        ArtemisDevice keyboard = _harness.AddKeyboard(TestLayouts.KeyboardAnsi, RgbKeyboardLayoutType.Unknown, "DE");
        keyboard.PhysicalLayout = KeyboardLayoutType.ISO;

        keyboard.Rebind(keyboard.RgbDevice);

        keyboard.PhysicalLayout.ShouldBe(KeyboardLayoutType.ISO);
        keyboard.IsPhysicalLayoutDetected.ShouldBeFalse();
        keyboard.IsLogicalLayoutDetected.ShouldBeTrue();
    }

    [Fact]
    public void TheVariantOfTheLayout_FollowsTheReportedPhysicalLayout()
    {
        ArtemisDevice keyboard = _harness.AddKeyboard(TestLayouts.KeyboardAnsi, RgbKeyboardLayoutType.ISO, null);

        ArtemisLayout layout = new(TestLayouts.KeyboardAnsi);
        keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBe(KeyboardLayoutType.ISO);
    }

    [Fact]
    public void TheVariantOfTheLayout_FollowsTheStoredPhysicalLayoutOfAKeyboardThatReportsAnUnknownOne()
    {
        ArtemisDevice keyboard = _harness.AddKeyboard(TestLayouts.KeyboardIso, RgbKeyboardLayoutType.Unknown, null);
        keyboard.PhysicalLayout = KeyboardLayoutType.ISO;
        keyboard.Rebind(keyboard.RgbDevice);

        ArtemisLayout layout = new(TestLayouts.KeyboardAnsi);
        keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBe(KeyboardLayoutType.ISO);
    }

    [Fact]
    public void DevicesThatArentKeyboards_NeverHaveADetectedPhysicalLayout()
    {
        ArtemisDevice headset = _harness.AddDevice(TestLayouts.Headset(4));
        ((TestDeviceProvider) headset.DeviceProvider).PhysicalLayouts = _ => KeyboardLayoutType.ISO;

        headset.Rebind(headset.RgbDevice);

        headset.PhysicalLayout.ShouldBe(KeyboardLayoutType.Unknown);
        headset.IsPhysicalLayoutDetected.ShouldBeFalse();
    }

    public void Dispose()
    {
        _harness.Dispose();
    }
}
