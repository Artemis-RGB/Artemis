using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Devices seen for the first time are placed next to the devices already on the surface instead of on top of them at
///     0,0. Devices with stored settings keep their place
/// </summary>
public class NewDevicePlacementTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly string Headset = Path.Combine(AppContext.BaseDirectory, "DefaultLayouts", "Artemis", "Headset", "Artemis 4 LEDs headset.xml");

    private IDeviceService Devices => Resolve<IDeviceService>();

    [Fact]
    public void TheFirstDevices_AreArrangedLikeAutoArrange()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip, Headset);
        ArtemisDevice keyboard = Device(RGBDeviceType.Keyboard);
        ArtemisDevice headset = Device(RGBDeviceType.Headset);
        ArtemisDevice strip = Device(RGBDeviceType.LedStripe);

        // The positions DeviceServiceTests.AutoArrangeDevices_PlacesDevicesAroundTheKeyboard expects
        (keyboard.X, keyboard.Y).ShouldBe((10f, 0f));
        (headset.X, headset.Y).ShouldBe((10 + 441 / 2f - 242 / 2f, 144 + 10 + 100f));
        (strip.X, strip.Y).ShouldBe((10 + 441 + 10f, 0f));
        strip.ZIndex.ShouldBe(2);
    }

    [Fact]
    public void ANewDevice_GoesWhereItsTypeBelongsNextToTheSurface()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Device(RGBDeviceType.Keyboard);
        Place(keyboard, 200, 100);

        ArtemisDevice headset = Arrive(provider, Headset);

        // Centered 100 below the keyboard
        (headset.X, headset.Y).ShouldBe((200 + 441 / 2f - 242 / 2f, 100 + 144 + 100f));
        (keyboard.X, keyboard.Y).ShouldBe((200f, 100f));
    }

    [Fact]
    public void ANewDeviceWithoutAPlaceOfItsOwn_GoesRightOfTheSurface()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        Place(Device(RGBDeviceType.Keyboard), 200, 100);

        // LED strips go next to a fan, there's none
        ArtemisDevice strip = Arrive(provider, TestLayouts.SmallLedStrip);

        (strip.X, strip.Y).ShouldBe((200 + 441 + 10f, 100f));
        strip.ZIndex.ShouldBe(2);
    }

    [Fact]
    public void ANewDeviceWhosePlaceIsTaken_GoesRightOfTheSurface()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        Place(Device(RGBDeviceType.Keyboard), 0, 0);
        // Right where the headset would go below the keyboard
        Place(Device(RGBDeviceType.LedStripe), 150, 260);

        ArtemisDevice headset = Arrive(provider, Headset);

        (headset.X, headset.Y).ShouldBe((441 + 10f, 0f));
        Overlaps(headset).ShouldBeFalse();
    }

    [Fact]
    public void DevicesWithStoredSettings_KeepTheirPlaceAndNewOnesGoNextToThem()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        Place(Device(RGBDeviceType.Keyboard), 300, 40);
        DisableFeature(provider);
        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));

        EnableFeature(provider);

        ArtemisDevice keyboard = Device(RGBDeviceType.Keyboard);
        ArtemisDevice strip = Device(RGBDeviceType.LedStripe);
        (keyboard.X, keyboard.Y).ShouldBe((300f, 40f));
        (strip.X, strip.Y).ShouldBe((300 + 441 + 10f, 40f));
    }

    [Fact]
    public void ThePlaceOfANewDevice_IsStored()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        Place(Device(RGBDeviceType.Keyboard), 200, 100);
        Arrive(provider, TestLayouts.SmallLedStrip);

        DisableFeature(provider);
        EnableFeature(provider);

        ArtemisDevice strip = Device(RGBDeviceType.LedStripe);
        (strip.X, strip.Y).ShouldBe((200 + 441 + 10f, 100f));
        strip.ZIndex.ShouldBe(2);
    }

    private ArtemisDevice Device(RGBDeviceType type)
    {
        return Devices.Devices.Single(d => d.DeviceType == type);
    }

    private void Place(ArtemisDevice device, float x, float y)
    {
        device.X = x;
        device.Y = y;
        Devices.SaveDevice(device);
    }

    // A device that arrives while the provider runs
    private ArtemisDevice Arrive(TestDeviceProvider provider, string layoutPath)
    {
        List<ArtemisDevice> before = Devices.Devices.ToList();
        provider.AddDevice(DeviceLayoutSerializer.Load(layoutPath));
        Wait.Until(() => Devices.Devices.Count == before.Count + 1, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        return Devices.Devices.Except(before).Single();
    }

    private bool Overlaps(ArtemisDevice device)
    {
        return Devices.Devices.Where(d => d != device).Any(d => d.Rectangle.IntersectsWith(device.Rectangle));
    }
}
