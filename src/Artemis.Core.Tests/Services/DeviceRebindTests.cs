using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Plugins.LayerBrushes;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     RGB.NET replaces a device with a new object when it comes back with different LEDs, the Artemis device stays the same
///     and takes over the new object
/// </summary>
public class DeviceRebindTests : ProfileServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly string HeadsetFolder = Path.Combine(AppContext.BaseDirectory, "DefaultLayouts", "Artemis", "Headset");

    private IDeviceService Devices => Resolve<IDeviceService>();
    private RGBSurface Surface => Resolve<IRenderService>().Surface;

    [Fact]
    public void AReplacedDevice_KeepsItsArtemisDeviceAndGetsTheNewRgbDevice()
    {
        TestDeviceProvider provider = AddDeviceProvider(Headset(2));
        ArtemisDevice headset = Devices.Devices.Single();
        IRGBDevice oldRgbDevice = headset.RgbDevice;
        List<string> events = RecordEvents(headset);

        ReplaceAndWait(provider, 0, Headset(4), headset);

        Devices.Devices.ShouldHaveSingleItem().ShouldBeSameAs(headset);
        headset.RgbDevice.ShouldNotBeSameAs(oldRgbDevice);
        headset.Leds.Count.ShouldBe(4);
        headset.Leds.ShouldAllBe(l => l.Device == headset && headset.RgbDevice.Leds.Contains(l.RgbLed));
        events.ShouldBe(["Offline", "Connected", "RgbDeviceChanged"]);
        headset.State.ShouldBe(ArtemisDeviceState.Connected);
        headset.StateReason.ShouldBe(ConnectionChangeReason.Rebound);
    }

    [Fact]
    public void AReplacedDevice_GetsItsLayoutColorCorrectionAndPlacementAgain()
    {
        TestDeviceProvider provider = AddDeviceProvider(Headset(2));
        ArtemisDevice headset = Devices.Devices.Single();
        headset.X = 100;
        headset.Y = 50;
        headset.Rotation = 90;
        headset.RedScale = 0.5f;

        ReplaceAndWait(provider, 0, Headset(4), headset);

        // The default layout depends on the number of LEDs, so it's the layout of the new device
        headset.Layout.ShouldNotBeNull().FilePath.ShouldEndWith("Artemis 4 LEDs headset.xml");
        headset.RgbDevice.ColorCorrections.OfType<ScaleColorCorrection>().ShouldHaveSingleItem();
        headset.RgbDevice.Location.ShouldBe(new Point(100, 50));
        headset.RgbDevice.Rotation.Degrees.ShouldBe(90);
        headset.RedScale.ShouldBe(0.5f);
        headset.Rectangle.ShouldBe(headset.RgbDevice.Boundary.ToSKRect());
    }

    [Fact]
    public void AReplacedDevice_IsAttachedInsteadOfTheOldOne()
    {
        TestDeviceProvider provider = AddDeviceProvider(Headset(2));
        ArtemisDevice headset = Devices.Devices.Single();
        IRGBDevice oldRgbDevice = headset.RgbDevice;

        ReplaceAndWait(provider, 0, Headset(4), headset);

        headset.RgbDevice.Surface.ShouldBeSameAs(Surface);
        oldRgbDevice.Surface.ShouldBeNull();
        Surface.Devices.ShouldBe([headset.RgbDevice]);
    }

    [Fact]
    public void AReplacedDisabledDevice_StaysDetached()
    {
        TestDeviceProvider provider = AddDeviceProvider(Headset(2));
        ArtemisDevice headset = Devices.Devices.Single();
        Devices.DisableDevice(headset);

        ReplaceAndWait(provider, 0, Headset(4), headset);

        headset.IsEnabled.ShouldBeFalse();
        headset.RgbDevice.Surface.ShouldBeNull();
        Surface.Devices.ShouldBeEmpty();
    }

    [Fact]
    public void AReplacedDevice_KeepsItsInputMappings()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        keyboard.InputMappings.Add(keyboard.LedIds[LedId.Keyboard_A], keyboard.LedIds[LedId.Keyboard_Escape]);

        ReplaceAndWait(provider, 0, TestLayouts.KeyboardIso, keyboard);

        (ArtemisLed original, ArtemisLed mapped) = keyboard.InputMappings.ShouldHaveSingleItem();
        original.ShouldBeSameAs(keyboard.LedIds[LedId.Keyboard_A]);
        mapped.ShouldBeSameAs(keyboard.LedIds[LedId.Keyboard_Escape]);
    }

    [Fact]
    public void AReplacedDevice_KeepsItsLedsInProfiles()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        TestLayerBrushProvider brushes = EnableFeature(new TestLayerBrushProvider());
        Profile profile = ProfileService.ActivateProfile(ProfileService.CreateProfileConfiguration(General, "Test profile", "TestTube"));
        Layer layer = AddLayer<SolidColorTestBrush>(profile, brushes, [keyboard.LedIds[LedId.Keyboard_A]]);
        layer.Save();

        ReplaceAndWait(provider, 0, TestLayouts.KeyboardIso, keyboard);
        ProfileService.UpdateProfiles(0);

        layer.Leds.ShouldHaveSingleItem().ShouldBeSameAs(keyboard.LedIds[LedId.Keyboard_A]);
    }

    [Fact]
    public void ADeviceThatComesBackAfterItWasRemoved_IsANewDevice()
    {
        TestDeviceProvider provider = AddDeviceProvider(Headset(2));
        ArtemisDevice headset = Devices.Devices.Single();
        provider.LastRgbDeviceProvider!.SimulateDepart(headset.RgbDevice.Id);
        Wait.Until(() => headset.State == ArtemisDeviceState.Disconnected, Timeout).ShouldBeTrue();
        provider.LastRgbDeviceProvider.Remove(headset.RgbDevice).ShouldBeTrue();
        Wait.Until(() => Devices.Devices.Count == 0, Timeout).ShouldBeTrue();

        provider.ReturnDevice(0);

        // Removed means gone, the stored settings still apply to the new Artemis device
        Wait.Until(() => Devices.Devices.Count == 1, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        Devices.Devices.Single().ShouldNotBeSameAs(headset);
        Devices.Devices.Single().Identifier.ShouldBe(headset.Identifier);
    }

    private static string Headset(int leds)
    {
        return Path.Combine(HeadsetFolder, leds == 1 ? "Artemis 1 LED headset.xml" : $"Artemis {leds} LEDs headset.xml");
    }

    private void ReplaceAndWait(TestDeviceProvider provider, int index, string layoutPath, ArtemisDevice device)
    {
        IRGBDevice oldRgbDevice = device.RgbDevice;
        provider.ReplaceDevice(index, DeviceLayoutSerializer.Load(layoutPath));
        Wait.Until(() => !ReferenceEquals(device.RgbDevice, oldRgbDevice), Timeout).ShouldBeTrue();
        WaitForDeviceService();
    }

    private List<string> RecordEvents(ArtemisDevice device)
    {
        List<string> events = [];
        Devices.DeviceStateChanged += (_, e) => events.Add(e.NewState.ToString());
        Devices.DeviceAdded += (_, _) => events.Add("Added");
        Devices.DeviceRemoved += (_, _) => events.Add("Removed");
        device.RgbDeviceChanged += (_, _) => events.Add("RgbDeviceChanged");
        return events;
    }
}
