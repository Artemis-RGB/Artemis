using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Storage.Repositories.Interfaces;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Screens that showed a device can outlive it, saving a device that was removed must not touch its stored settings
/// </summary>
public class DeviceSaveTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private IDeviceRepository Repository => Resolve<IDeviceRepository>();

    [Fact]
    public void SavingARemovedDevice_DoesNotOverwriteTheDeviceThatCameBack()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice removed = Devices.Devices.Single();
        removed.X = 100;
        Devices.SaveDevice(removed);
        DisableFeature(provider);
        EnableFeature(provider);
        ArtemisDevice current = Devices.Devices.Single();
        current.ShouldNotBeSameAs(removed);
        current.X = 200;
        Devices.SaveDevice(current);

        removed.X = 300;
        Devices.SaveDevice(removed);

        Repository.Get(current.Identifier).ShouldNotBeNull().X.ShouldBe(200);
        current.X.ShouldBe(200);
    }

    [Fact]
    public void SavingAForgottenDevice_DoesNotBringBackItsSettings()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        provider.LastRgbDeviceProvider!.SimulateDepart(keyboard.RgbDevice.Id);
        Wait.Until(() => keyboard.State == ArtemisDeviceState.Disconnected, Timeout).ShouldBeTrue();
        Devices.ForgetDevice(keyboard).ShouldBeTrue();

        keyboard.X = 300;
        Devices.SaveDevice(keyboard);

        Repository.GetAll().ShouldBeEmpty();
        Devices.GetOfflineDevices().ShouldBeEmpty();
    }

    [Fact]
    public void SavingADisconnectedDevice_SavesIt()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        provider.LastRgbDeviceProvider!.SimulateDepart(keyboard.RgbDevice.Id);
        Wait.Until(() => keyboard.State == ArtemisDeviceState.Disconnected, Timeout).ShouldBeTrue();

        keyboard.X = 300;
        Devices.SaveDevice(keyboard);

        Repository.Get(keyboard.Identifier).ShouldNotBeNull().X.ShouldBe(300);
    }
}
