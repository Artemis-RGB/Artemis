using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;
using KeyboardLayoutType = Artemis.Core.KeyboardLayoutType;
using RgbKeyboardLayoutType = RGB.NET.Core.KeyboardLayoutType;

namespace Artemis.Core.Tests.Models;

/// <summary>
///     The physical layout of keyboards, detected by RGB.NET for device providers that detect it or selected by the user.
/// </summary>
public class ArtemisDevicePhysicalLayoutTests : IDisposable
{
    private readonly RenderHarness _harness = new();
    private readonly ArtemisDevice _keyboard;
    private readonly TestDeviceProvider _deviceProvider;

    public ArtemisDevicePhysicalLayoutTests()
    {
        // An ISO keyboard that reports its physical layout, while the user selected ANSI before
        _keyboard = _harness.AddKeyboard(TestLayouts.KeyboardAnsi, RgbKeyboardLayoutType.ISO, null);
        _deviceProvider = (TestDeviceProvider) _keyboard.DeviceProvider;
        _keyboard.PhysicalLayout = KeyboardLayoutType.ANSI;
    }

    [Fact]
    public void TheReportedPhysicalLayout_ReplacesTheStoredOne()
    {
        _deviceProvider.DetectsPhysicalLayout = true;

        _keyboard.Rebind(_keyboard.RgbDevice);

        _keyboard.PhysicalLayout.ShouldBe(KeyboardLayoutType.ISO);
    }

    [Fact]
    public void AProviderThatDoesNotDetectThePhysicalLayout_KeepsTheStoredOne()
    {
        _keyboard.Rebind(_keyboard.RgbDevice);

        _keyboard.PhysicalLayout.ShouldBe(KeyboardLayoutType.ANSI);
    }

    [Fact]
    public void TheVariantOfTheLayout_FollowsTheReportedPhysicalLayout()
    {
        _deviceProvider.DetectsPhysicalLayout = true;
        _keyboard.Rebind(_keyboard.RgbDevice);

        ArtemisLayout layout = new(TestLayouts.KeyboardAnsi);
        _keyboard.ApplyLayout(layout, false, false);

        layout.Variant.ShouldBe(KeyboardLayoutType.ISO);
    }

    [Fact]
    public void TheVariantOfTheLayout_FollowsTheStoredPhysicalLayoutOfAProviderThatDoesNotDetectIt()
    {
        _keyboard.Rebind(_keyboard.RgbDevice);

        ArtemisLayout layout = new(TestLayouts.KeyboardAnsi);
        _keyboard.ApplyLayout(layout, false, false);

        // ANSI is the layout itself, ISO its variant
        layout.Variant.ShouldBeNull();
    }

    [Fact]
    public void DevicesThatArentKeyboards_KeepTheirPhysicalLayout()
    {
        ArtemisDevice headset = _harness.AddDevice(TestLayouts.Headset(4));
        ((TestDeviceProvider) headset.DeviceProvider).DetectsPhysicalLayout = true;

        headset.Rebind(headset.RgbDevice);

        headset.PhysicalLayout.ShouldBe(KeyboardLayoutType.Unknown);
    }

    public void Dispose()
    {
        _harness.Dispose();
    }
}
