using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Rendering;

namespace Artemis.Core.Tests.Models;

/// <summary>
///     The logical layout of keyboards whose device provider detects it.
/// </summary>
public class ArtemisDeviceLogicalLayoutTests : IDisposable
{
    private readonly RenderHarness _harness = new();
    private readonly ArtemisDevice _keyboard;
    private readonly TestDeviceProvider _deviceProvider;

    public ArtemisDeviceLogicalLayoutTests()
    {
        _keyboard = _harness.AddDevice(TestLayouts.KeyboardAnsi);
        _deviceProvider = (TestDeviceProvider) _keyboard.DeviceProvider;
        _keyboard.LogicalLayout = "DE";
    }

    [Fact]
    public void ADetectedLogicalLayout_ReplacesTheStoredOne()
    {
        _deviceProvider.LogicalLayouts = _ => "US";

        _keyboard.Rebind(_keyboard.RgbDevice);

        _keyboard.LogicalLayout.ShouldBe("US");
    }

    [Fact]
    public void AProviderThatCannotTellTheLogicalLayout_KeepsTheStoredOne()
    {
        _deviceProvider.LogicalLayouts = _ => null;

        _keyboard.Rebind(_keyboard.RgbDevice);

        _keyboard.LogicalLayout.ShouldBe("DE");
    }

    public void Dispose()
    {
        _harness.Dispose();
    }
}
