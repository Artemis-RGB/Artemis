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
///     Device providers restart their RGB.NET provider after settings that go into its options changed, without disabling
///     and enabling the feature
/// </summary>
public class DeviceProviderRestartTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private RGBSurface Surface => Resolve<IRenderService>().Surface;

    [Fact]
    public async Task Restart_StartsANewRgbProviderWithTheSameDevices()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        DebugDeviceProvider oldRgbProvider = provider.LastRgbDeviceProvider!;
        List<string> events = [];
        Devices.DeviceProviderRemoved += (_, _) => events.Add("ProviderRemoved");
        Devices.DeviceProviderAdded += (_, _) => events.Add("ProviderAdded");

        await provider.Restart();

        provider.CreatedProviders.ShouldBe(2);
        oldRgbProvider.State.ShouldBe(ProviderState.Stopped);
        provider.RgbDeviceProvider.ShouldBeSameAs(provider.LastRgbDeviceProvider);
        provider.RgbDeviceProvider.ShouldNotBeSameAs(oldRgbProvider);
        provider.State.ShouldBe(ProviderState.Ready);
        events.ShouldBe(["ProviderRemoved", "ProviderAdded"]);

        ArtemisDevice keyboard = Devices.Devices.ShouldHaveSingleItem();
        keyboard.RgbDevice.ShouldBeSameAs(provider.RgbDeviceProvider!.Devices.Single());
        keyboard.RgbDevice.Surface.ShouldBeSameAs(Surface);
        // It's no disable and enable of the feature
        provider.IsEnabled.ShouldBeTrue();
        (provider.EnableCalls, provider.DisableCalls).ShouldBe((1, 0));
    }

    [Fact]
    public async Task Restart_KeepsTheStoredSettingsOfTheDevices()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        ArtemisDevice keyboard = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        keyboard.X = 100;
        keyboard.Y = 50;
        Devices.SaveDevice(keyboard);
        Devices.DisableDevice(Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe));

        await provider.Restart();

        ArtemisDevice newKeyboard = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        ArtemisDevice newStrip = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe);
        (newKeyboard.X, newKeyboard.Y).ShouldBe((100f, 50f));
        newStrip.IsEnabled.ShouldBeFalse();
        newStrip.RgbDevice.Surface.ShouldBeNull();
    }

    [Fact]
    public async Task Restart_OfADisabledFeature_DoesNothing()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        DisableFeature(provider);

        await provider.Restart();

        provider.CreatedProviders.ShouldBe(1);
        provider.RgbDeviceProvider.ShouldBeNull();
        Devices.Devices.ShouldBeEmpty();
    }

    [Fact]
    public async Task ARestartThatFails_DisablesTheFeature()
    {
        EnumeratingDeviceProvider provider = new();
        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.KeyboardAnsi));
        EnableFeature(provider);
        WaitForDeviceService();
        provider.FailNextStart = ProviderProblemKind.SdkNotFound;

        await Should.ThrowAsync<ArtemisPluginException>(provider.Restart());

        provider.IsEnabled.ShouldBeFalse();
        provider.Info.LoadException.ShouldBeOfType<ArtemisPluginException>();
        provider.RgbDeviceProvider.ShouldBeNull();
        Devices.Devices.ShouldBeEmpty();
    }

    [Fact]
    public async Task ARestartDuringADisable_EndsDisabled()
    {
        EnumeratingDeviceProvider provider = new() {StopDelay = TimeSpan.FromMilliseconds(300)};
        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.KeyboardAnsi));
        EnableFeature(provider);
        WaitForDeviceService();

        Task restart = provider.Restart();
        Thread.Sleep(50);
        DisableFeature(provider);
        await restart;

        provider.IsEnabled.ShouldBeFalse();
        provider.RgbDeviceProvider.ShouldBeNull();
        WaitForDeviceService();
        Devices.Devices.ShouldBeEmpty();
        Surface.Providers.ShouldBeEmpty();
    }

    [Fact]
    public async Task ARestartWhileTheFeatureIsBeingDisabled_DoesNothing()
    {
        EnumeratingDeviceProvider provider = new() {StopDelay = TimeSpan.FromMilliseconds(300)};
        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.KeyboardAnsi));
        EnableFeature(provider);
        WaitForDeviceService();

        Task disable = Task.Run(() => DisableFeature(provider));
        Thread.Sleep(50);
        await provider.Restart();
        await disable;

        provider.IsEnabled.ShouldBeFalse();
        provider.RgbDeviceProvider.ShouldBeNull();
        WaitForDeviceService();
        Devices.Devices.ShouldBeEmpty();
        Surface.Providers.ShouldBeEmpty();
    }
}
