using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Releasing the control over the devices, like before the system goes to sleep or while the session is locked, and
///     taking it back
/// </summary>
public class DeviceControlTests : ProfileServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private RGBSurface Surface => Resolve<IRenderService>().Surface;

    [Fact]
    public async Task ReleaseControl_SuspendsTheDevicesAndStopsWritingThem()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        RenderUntilWritten(rgbDeviceProvider, keyboard);

        await Devices.ReleaseControlAsync();

        WaitForState(keyboard, ArtemisDeviceState.Suspended);
        keyboard.StateReason.ShouldBe(ConnectionChangeReason.ControlReleased);
        Devices.IsControlReleased.ShouldBeTrue();
        // It stays where it is, enabled and on the surface
        keyboard.IsEnabled.ShouldBeTrue();
        keyboard.RgbDevice.Surface.ShouldBeSameAs(Surface);
        provider.IsEnabled.ShouldBeTrue();

        rgbDeviceProvider.ClearWrites();
        for (int i = 0; i < 5; i++)
            Surface.Update(UpdateFlags.FlushLeds);
        Thread.Sleep(200);
        rgbDeviceProvider.GetWrites(keyboard.RgbDevice.Id).ShouldBeEmpty();
    }

    [Fact]
    public async Task ResumeControl_ConnectsTheDevicesAndWritesThemCompletely()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        await Devices.ReleaseControlAsync();
        WaitForState(keyboard, ArtemisDeviceState.Suspended);
        rgbDeviceProvider.ClearWrites();

        await Devices.ResumeControlAsync();

        WaitForState(keyboard, ArtemisDeviceState.Connected);
        keyboard.StateReason.ShouldBe(ConnectionChangeReason.ControlResumed);
        Devices.IsControlReleased.ShouldBeFalse();
        int ledCount = keyboard.RgbDevice.Leds.Count();
        Wait.Until(() =>
        {
            Surface.Update(UpdateFlags.FlushLeds);
            return rgbDeviceProvider.GetWrites(keyboard.RgbDevice.Id).Select(w => w.Slot).Distinct().Count() == ledCount;
        }, Timeout).ShouldBeTrue();
    }

    [Fact]
    public async Task DeviceProviders_AreToldAfterReleasingAndBeforeResuming()
    {
        ControlTestDeviceProvider provider = AddDeviceProvider(new ControlTestDeviceProvider(), TestLayouts.KeyboardAnsi);

        await Devices.ReleaseControlAsync();

        provider.Released.ShouldHaveSingleItem().ShouldBe([DeviceConnectionState.Suspended]);
        provider.Resuming.ShouldBeEmpty();

        await Devices.ResumeControlAsync();

        provider.Resuming.ShouldHaveSingleItem().ShouldBe([DeviceConnectionState.Suspended]);
        provider.Released.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ADeviceProviderEnabledWhileReleased_ReleasesItsControlToo()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);
        await Devices.ReleaseControlAsync();

        ControlTestDeviceProvider late = AddDeviceProvider(new ControlTestDeviceProvider(), TestLayouts.SmallLedStrip);

        ArtemisDevice strip = Devices.Devices.Single(d => d.DeviceProvider == late);
        WaitForState(strip, ArtemisDeviceState.Suspended);
        Wait.Until(() => late.Released.Count == 1, Timeout).ShouldBeTrue();

        await Devices.ResumeControlAsync();

        WaitForState(strip, ArtemisDeviceState.Connected);
    }

    [Fact]
    public async Task ADeviceProviderThatFailsToRelease_DoesNotKeepTheOthersFromIt()
    {
        ControlTestDeviceProvider failing = AddDeviceProvider(new ControlTestDeviceProvider {FailRelease = true}, TestLayouts.SmallLedStrip);
        TestDeviceProvider regular = AddDeviceProvider(TestLayouts.KeyboardAnsi);

        await Should.NotThrowAsync(Devices.ReleaseControlAsync);

        failing.Released.Count.ShouldBe(1);
        WaitForState(Devices.Devices.Single(d => d.DeviceProvider == regular), ArtemisDeviceState.Suspended);
    }

    [Fact]
    public async Task ResumeControl_WithoutARelease_LeavesTheDevicesConnected()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        List<DeviceStateEventArgs> changes = [];
        Devices.DeviceStateChanged += (_, e) => changes.Add(e);

        await Devices.ResumeControlAsync();
        WaitForDeviceService();

        keyboard.State.ShouldBe(ArtemisDeviceState.Connected);
        changes.ShouldBeEmpty();
    }

    [Fact]
    public async Task ADisabledDevice_IsNotWrittenWhenTheControlIsTakenBack()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        ArtemisDevice keyboard = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        ArtemisDevice strip = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe);
        Devices.DisableDevice(strip);
        WaitForDeviceService();
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        await Devices.ReleaseControlAsync();
        WaitForState(keyboard, ArtemisDeviceState.Suspended);
        rgbDeviceProvider.ClearWrites();

        await Devices.ResumeControlAsync();
        WaitForState(keyboard, ArtemisDeviceState.Connected);
        RenderUntilWritten(rgbDeviceProvider, keyboard);
        // Writing happens on RGB.NET's own threads, give a write of the strip the time to show up
        Thread.Sleep(300);

        rgbDeviceProvider.GetWrites(strip.RgbDevice.Id).ShouldBeEmpty();
    }

    private void WaitForState(ArtemisDevice device, ArtemisDeviceState state)
    {
        Wait.Until(() => device.State == state, Timeout).ShouldBeTrue($"{device} didn't become {state}, it's {device.State}");
        WaitForDeviceService();
    }

    // Renders frames that write every LED of the attached devices until the device got written, writing happens on
    // RGB.NET's own threads
    private void RenderUntilWritten(DebugDeviceProvider provider, ArtemisDevice device)
    {
        Wait.Until(() =>
        {
            Surface.Update(UpdateFlags.FlushLeds);
            return provider.GetWrites(device.RgbDevice.Id).Length > 0;
        }, Timeout).ShouldBeTrue();
    }
}
