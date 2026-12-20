using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Storage.Repositories.Interfaces;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using SkiaSharp;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     A device provider can have Artemis turn off the LEDs of its devices before it stops. A stopping RGB.NET provider drops
///     colors it didn't write yet, so Artemis waits for the black frame to be written
/// </summary>
public class DeviceTurnOffTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    // Long enough that the black frame is still waiting to be written when the provider stops
    private static readonly TimeSpan RateLimit = TimeSpan.FromMilliseconds(500);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private IRenderService RenderService => Resolve<IRenderService>();

    [Fact]
    public void DisablingAProviderThatTurnsLedsOff_WritesBlackBeforeItStops()
    {
        TestDeviceProvider provider = AddDeviceProvider(new TestDeviceProvider {TurnOffLeds = true, MinUpdateInterval = RateLimit}, TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        using IDisposable red = LightUp(rgbDeviceProvider, keyboard);

        DisableFeature(provider);

        LastWritesShouldBe(rgbDeviceProvider, keyboard, SKColors.Black);
        rgbDeviceProvider.State.ShouldBe(ProviderState.Stopped);
    }

    [Fact]
    public void DisablingAProviderThatDoesNotTurnLedsOff_LeavesTheLastColors()
    {
        TestDeviceProvider provider = AddDeviceProvider(new TestDeviceProvider {MinUpdateInterval = RateLimit}, TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        using IDisposable red = LightUp(rgbDeviceProvider, keyboard);

        DisableFeature(provider);

        LastWritesShouldBe(rgbDeviceProvider, keyboard, SKColors.Red);
    }

    [Fact]
    public void TurningLedsOffInTheSettings_TurnsThemOffWhenTheProviderStops()
    {
        TestDeviceProvider provider = AddDeviceProvider(new TestDeviceProvider {MinUpdateInterval = RateLimit}, TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        using IDisposable red = LightUp(rgbDeviceProvider, keyboard);

        provider.TurnOffLedsOnStopSetting!.Value = true;
        DisableFeature(provider);

        LastWritesShouldBe(rgbDeviceProvider, keyboard, SKColors.Black);
    }

    [Fact]
    public void TheSetting_IsStoredWithTheSettingsOfThePlugin()
    {
        TestDeviceProvider provider = AddDeviceProvider(new TestDeviceProvider {TurnOffLeds = true}, TestLayouts.KeyboardAnsi);

        PluginSetting<bool> setting = provider.TurnOffLedsOnStopSetting!;
        setting.Value.ShouldBeTrue();
        setting.Value = false;
        setting.Save();

        Resolve<IPluginRepository>().GetSettingByNameAndGuid("TurnOffLedsOnStop.TestDeviceProvider", provider.Plugin.Guid)!.Value.ShouldBe("false");
        provider.TurnOffLedsOnStop.ShouldBeFalse();
    }

    [Fact]
    public async Task StopAll_TurnsOffTheLedsOfProvidersThatTurnLedsOff()
    {
        TestDeviceProvider turningOff = AddDeviceProvider(new TestDeviceProvider {TurnOffLeds = true, MinUpdateInterval = RateLimit}, TestLayouts.KeyboardAnsi);
        ControlTestDeviceProvider keeping = AddDeviceProvider(new ControlTestDeviceProvider {MinUpdateInterval = RateLimit}, TestLayouts.SmallLedStrip);
        ArtemisDevice keyboard = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        ArtemisDevice strip = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe);
        using IDisposable red = LightUp(turningOff.LastRgbDeviceProvider!, keyboard);
        using IDisposable redStrip = LightUp(keeping.LastRgbDeviceProvider!, strip);

        await Devices.StopAllAsync(Timeout);

        LastWritesShouldBe(turningOff.LastRgbDeviceProvider!, keyboard, SKColors.Black);
        LastWritesShouldBe(keeping.LastRgbDeviceProvider!, strip, SKColors.Red);
    }

    [Fact]
    public void TurningOffLeds_LeavesDisabledDevicesAlone()
    {
        TestDeviceProvider provider = AddDeviceProvider(new TestDeviceProvider {TurnOffLeds = true}, TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        ArtemisDevice keyboard = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        ArtemisDevice strip = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe);
        Devices.DisableDevice(strip);
        WaitForDeviceService();
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        rgbDeviceProvider.ClearWrites();

        DisableFeature(provider);

        LastWritesShouldBe(rgbDeviceProvider, keyboard, SKColors.Black);
        rgbDeviceProvider.GetWrites(strip.RgbDevice.Id).ShouldBeEmpty();
    }

    [Fact]
    public async Task RestartingAProvider_DoesNotTurnOffItsLeds()
    {
        TestDeviceProvider provider = AddDeviceProvider(new TestDeviceProvider {TurnOffLeds = true, MinUpdateInterval = RateLimit}, TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        using IDisposable red = LightUp(rgbDeviceProvider, keyboard);

        await provider.Restart();

        provider.LastRgbDeviceProvider.ShouldNotBeSameAs(rgbDeviceProvider);
        LastWritesShouldBe(rgbDeviceProvider, keyboard, SKColors.Red);
    }

    // Shows red on the device until the returned object is disposed, and renders until red was written
    private IDisposable LightUp(DebugDeviceProvider provider, ArtemisDevice device)
    {
        IDisposable overlay = RenderService.AddOverlay(device.Leds, SKColors.Red);
        Wait.Until(() =>
        {
            RenderService.Surface.Update(UpdateFlags.FlushLeds);
            return LastWritesAre(provider, device, SKColors.Red);
        }, Timeout).ShouldBeTrue();
        return overlay;
    }

    private static void LastWritesShouldBe(DebugDeviceProvider provider, ArtemisDevice device, SKColor color)
    {
        LastWritesAre(provider, device, color).ShouldBeTrue($"The last writes of {device} aren't {color}");
    }

    private static bool LastWritesAre(DebugDeviceProvider provider, ArtemisDevice device, SKColor color)
    {
        List<RecordedWrite> last = provider.GetWrites(device.RgbDevice.Id).GroupBy(w => w.Slot).Select(g => g.MaxBy(w => w.WriteNumber)).ToList();
        return last.Count == device.Leds.Count && last.All(w => w.Color.R == color.Red && w.Color.G == color.Green && w.Color.B == color.Blue);
    }
}
