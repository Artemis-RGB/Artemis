using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Plugins.LayerBrushes;
using Artemis.Core.Tests.Infrastructure.Services;
using HPPH;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Devices that disconnect, are suspended or go offline: they keep their state, their place on the surface and their
///     LEDs in profiles until their provider removes them
/// </summary>
public class DeviceStateTests : ProfileServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private RGBSurface Surface => Resolve<IRenderService>().Surface;

    [Fact]
    public void ANewDevice_IsConnected()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);

        ArtemisDevice keyboard = Devices.Devices.Single();
        keyboard.State.ShouldBe(ArtemisDeviceState.Connected);
        keyboard.StateReason.ShouldBeNull();
        keyboard.StateException.ShouldBeNull();
    }

    [Fact]
    public void ADeviceThatDeparts_IsDisconnectedAndKeepsItsPlace()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        List<DeviceStateEventArgs> changes = RecordStateChanges();

        provider.LastRgbDeviceProvider!.SimulateDepart(keyboard.RgbDevice.Id);

        WaitForState(keyboard, ArtemisDeviceState.Disconnected);
        keyboard.StateReason.ShouldBe(ConnectionChangeReason.Departed);
        DeviceStateEventArgs change = changes.ShouldHaveSingleItem();
        change.Device.ShouldBeSameAs(keyboard);
        (change.OldState, change.NewState, change.Reason).ShouldBe((ArtemisDeviceState.Connected, ArtemisDeviceState.Disconnected, ConnectionChangeReason.Departed));
        Devices.EnabledDevices.ShouldContain(keyboard);
        keyboard.RgbDevice.Surface.ShouldBeSameAs(Surface);
    }

    [Fact]
    public void ADeviceThatReturns_IsConnectedAgainAsTheSameDevice()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        IRGBDevice rgbDevice = keyboard.RgbDevice;
        List<DeviceStateEventArgs> changes = RecordStateChanges();
        provider.LastRgbDeviceProvider!.SimulateDepart(rgbDevice.Id);
        WaitForState(keyboard, ArtemisDeviceState.Disconnected);

        provider.ReturnDevice(0);

        WaitForState(keyboard, ArtemisDeviceState.Connected);
        keyboard.StateReason.ShouldBe(ConnectionChangeReason.Rebound);
        keyboard.RgbDevice.ShouldBeSameAs(rgbDevice);
        Devices.Devices.ShouldHaveSingleItem().ShouldBeSameAs(keyboard);
        changes.Select(c => c.NewState).ShouldBe([ArtemisDeviceState.Disconnected, ArtemisDeviceState.Connected]);
    }

    [Fact]
    public void ADisconnectedDevice_KeepsItsLedsInProfilesAndShowsTheCurrentFrameWhenItReturns()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        Layer layer = AddRedLayer(keyboard.GetLed(LedId.Keyboard_A, false)!);
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;
        RenderUntilWritten(rgbDeviceProvider, keyboard);

        rgbDeviceProvider.SimulateDepart(keyboard.RgbDevice.Id);
        WaitForState(keyboard, ArtemisDeviceState.Disconnected);
        rgbDeviceProvider.ClearWrites();
        ProfileService.UpdateProfiles(0);
        for (int i = 0; i < 5; i++)
            Surface.Update(UpdateFlags.FlushLeds);
        Thread.Sleep(200);

        layer.Leds.ShouldHaveSingleItem().ShouldBeSameAs(keyboard.GetLed(LedId.Keyboard_A, false));
        rgbDeviceProvider.GetWrites(keyboard.RgbDevice.Id).ShouldBeEmpty();

        // Returning writes all LEDs of the current frame, the red one included
        provider.ReturnDevice(0);
        WaitForState(keyboard, ArtemisDeviceState.Connected);
        RenderUntilWritten(rgbDeviceProvider, keyboard);
        IReadOnlyCollection<RecordedWrite> writes = rgbDeviceProvider.GetWrites(keyboard.RgbDevice.Id);
        writes.Select(w => w.Slot).Distinct().Count().ShouldBe(keyboard.RgbDevice.Leds.Count());
        writes.Where(w => w.Color is {R: 255, G: 0, B: 0}).Select(w => w.Slot).Distinct().ShouldHaveSingleItem();
    }

    [Fact]
    public void ALostSession_DisconnectsAllDevicesAndRestoringItReconnectsThem()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        List<ArtemisDevice> devices = Devices.Devices.ToList();
        List<IRGBDevice> rgbDevices = devices.Select(d => d.RgbDevice).ToList();

        provider.LastRgbDeviceProvider!.SimulateSessionLost();

        foreach (ArtemisDevice device in devices)
            WaitForState(device, ArtemisDeviceState.Disconnected);
        devices.ShouldAllBe(d => d.StateReason == ConnectionChangeReason.SessionLost);
        provider.State.ShouldBe(ProviderState.Lost);
        Devices.Devices.ShouldBe(devices, ignoreOrder: true);

        provider.LastRgbDeviceProvider.SimulateSessionRestored();

        foreach (ArtemisDevice device in devices)
            WaitForState(device, ArtemisDeviceState.Connected);
        devices.ShouldAllBe(d => d.StateReason == ConnectionChangeReason.SessionRestored);
        devices.Select(d => d.RgbDevice).ShouldBe(rgbDevices);
    }

    [Fact]
    public void FailingWrites_DisconnectADeviceUntilItReconnects()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        provider.LastRgbDeviceProvider!.FailNextWrites(keyboard.RgbDevice.Id, 3);

        // RGB.NET gives up on a device after three failed writes in a row
        Wait.Until(() =>
        {
            Surface.Update(UpdateFlags.FlushLeds);
            return keyboard.State == ArtemisDeviceState.Disconnected;
        }, Timeout).ShouldBeTrue();
        keyboard.StateReason.ShouldBe(ConnectionChangeReason.WriteFailures);

        // And tries again after a second
        WaitForState(keyboard, ArtemisDeviceState.Connected);
        keyboard.StateReason.ShouldBe(ConnectionChangeReason.Rebound);
        Devices.Devices.ShouldHaveSingleItem().ShouldBeSameAs(keyboard);
    }

    [Fact]
    public void ADeviceItsProviderRemoves_GoesOfflineBeforeItIsRemoved()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        List<string> events = RecordStateChangesAndRemovals();
        provider.LastRgbDeviceProvider!.SimulateDepart(keyboard.RgbDevice.Id);
        WaitForState(keyboard, ArtemisDeviceState.Disconnected);

        provider.LastRgbDeviceProvider.Remove(keyboard.RgbDevice).ShouldBeTrue();

        Wait.Until(() => Devices.Devices.Count == 0, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        keyboard.State.ShouldBe(ArtemisDeviceState.Offline);
        keyboard.StateReason.ShouldBe(ConnectionChangeReason.Removed);
        events.ShouldBe(["Disconnected", "Offline", "Removed"]);
    }

    [Fact]
    public void DisablingTheDeviceProvider_TakesItsDevicesOffline()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        List<string> events = RecordStateChangesAndRemovals();

        DisableFeature(provider);

        keyboard.State.ShouldBe(ArtemisDeviceState.Offline);
        keyboard.StateReason.ShouldBe(ConnectionChangeReason.Removed);
        events.ShouldBe(["Offline", "Removed"]);
    }

    private List<DeviceStateEventArgs> RecordStateChanges()
    {
        List<DeviceStateEventArgs> changes = [];
        Devices.DeviceStateChanged += (_, e) => changes.Add(e);
        return changes;
    }

    private List<string> RecordStateChangesAndRemovals()
    {
        List<string> events = [];
        Devices.DeviceStateChanged += (_, e) => events.Add(e.NewState.ToString());
        Devices.DeviceRemoved += (_, _) => events.Add("Removed");
        return events;
    }

    private void WaitForState(ArtemisDevice device, ArtemisDeviceState state)
    {
        Wait.Until(() => device.State == state, Timeout).ShouldBeTrue($"{device} didn't become {state}, it's {device.State}");
        WaitForDeviceService();
    }

    private Layer AddRedLayer(ArtemisLed led)
    {
        TestLayerBrushProvider brushes = EnableFeature(new TestLayerBrushProvider());
        ProfileConfiguration configuration = ProfileService.CreateProfileConfiguration(General, "Red", "TestTube");
        Profile profile = ProfileService.ActivateProfile(configuration);
        // The solid test brush is red by default
        Layer layer = AddLayer<SolidColorTestBrush>(profile, brushes, [led]);
        layer.Save();
        return layer;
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
