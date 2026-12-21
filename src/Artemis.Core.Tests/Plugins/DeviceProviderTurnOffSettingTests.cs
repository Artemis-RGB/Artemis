using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;

namespace Artemis.Core.Tests.Plugins;

/// <summary>
///     The turn-off setting of a device provider that isn't loaded with the Artemis services, <see cref="Services.DeviceTurnOffTests" />
///     covers the setting of a loaded provider.
/// </summary>
public class DeviceProviderTurnOffSettingTests : IDisposable
{
    private readonly RenderHarness _harness = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutSettings_TheDefaultIsUsed(bool turnOffLeds)
    {
        TestDeviceProvider provider = (TestDeviceProvider) _harness.AddDevice(TestLayouts.KeyboardAnsi).DeviceProvider;
        provider.TurnOffLeds = turnOffLeds;

        provider.TurnOffLedsOnStopSetting.ShouldBeNull();
        provider.TurnOffLedsOnStop.ShouldBe(turnOffLeds);
    }

    public void Dispose()
    {
        _harness.Dispose();
    }
}
