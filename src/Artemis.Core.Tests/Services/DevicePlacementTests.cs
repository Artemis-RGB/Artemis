using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     A device's placement (position, rotation and scale) is applied to its RGB.NET device right away, whether it's
///     attached to the surface or not
/// </summary>
public class DevicePlacementTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private RGBSurface Surface => Resolve<IRenderService>().Surface;

    [Fact]
    public void StoredPlacement_IsAppliedBeforeTheDeviceIsAttached()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        Place(Devices.Devices.Single(), 100, 50, 90, 2);
        DisableFeature(provider);
        List<Placement> whenAttached = CapturePlacementWhenAttached();

        EnableFeature(provider);

        whenAttached.ShouldHaveSingleItem().ShouldBe(new Placement(new Point(100, 50), 90, 2));
    }

    [Fact]
    public void StoredPlacement_IsAppliedBeforeADeviceThatArrivesLaterIsAttached()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        ArtemisDevice strip = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe);
        Place(strip, 500, 20, 180, 1.5f);
        provider.LastRgbDeviceProvider!.SimulateDepart(strip.RgbDevice.Id);
        Wait.Until(() => strip.RgbDevice.ConnectionState == DeviceConnectionState.Disconnected, Timeout).ShouldBeTrue();
        provider.LastRgbDeviceProvider.Remove(strip.RgbDevice).ShouldBeTrue();
        Wait.Until(() => Devices.Devices.Count == 1, Timeout).ShouldBeTrue();
        List<Placement> whenAttached = CapturePlacementWhenAttached();

        provider.ReturnDevice(1);

        Wait.Until(() => Devices.Devices.Count == 2, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        whenAttached.ShouldHaveSingleItem().ShouldBe(new Placement(new Point(500, 20), 180, 1.5f));
    }

    [Fact]
    public void ADisabledDevice_IsWhereItWasStored()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        Place(keyboard, 100, 50);
        Devices.DisableDevice(keyboard);

        DisableFeature(provider);
        EnableFeature(provider);

        ArtemisDevice reloaded = Devices.Devices.Single();
        reloaded.IsEnabled.ShouldBeFalse();
        reloaded.RgbDevice.Surface.ShouldBeNull();
        reloaded.RgbDevice.Location.ShouldBe(new Point(100, 50));
        reloaded.Rectangle.Location.ShouldBe(new global::SkiaSharp.SKPoint(100, 50));
    }

    [Fact]
    public void MovingADisabledDevice_MovesItsLeds()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        Devices.DisableDevice(keyboard);
        float startX = keyboard.X;
        float escapeLeft = keyboard.LedIds[LedId.Keyboard_Escape].AbsoluteRectangle.Left;

        keyboard.X = 300;

        keyboard.RgbDevice.Location.X.ShouldBe(300);
        keyboard.Rectangle.Left.ShouldBe(300);
        keyboard.LedIds[LedId.Keyboard_Escape].AbsoluteRectangle.Left.ShouldBe(escapeLeft + 300 - startX);
    }

    [Fact]
    public void RotatingADeviceAtTheOrigin_RotatesIt()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();
        keyboard.X = 0;
        keyboard.Y = 0;
        Size size = keyboard.RgbDevice.Size;

        keyboard.Rotation = 90;

        (keyboard.X, keyboard.Y).ShouldBe((0f, 0f));
        keyboard.RgbDevice.Boundary.Size.Width.ShouldBe(size.Height, 0.01f);
        keyboard.RgbDevice.Boundary.Size.Height.ShouldBe(size.Width, 0.01f);
        keyboard.Rectangle.Width.ShouldBe(size.Height, 0.01f);
    }

    [Fact]
    public void AutoArrangeDevices_PlacesDisabledDevicesLikeEnabledOnes()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        ArtemisDevice keyboard = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard);
        ArtemisDevice strip = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe);
        Devices.DisableDevice(keyboard);

        Devices.AutoArrangeDevices(false);

        // The same positions as with both devices enabled: the strip goes 10 to the right of the keyboard
        (keyboard.X, keyboard.Y).ShouldBe((10f, 0f));
        (strip.X, strip.Y).ShouldBe((10 + 441 + 10f, 0f));
    }

    private void Place(ArtemisDevice device, float x, float y, float rotation = 0, float scale = 1)
    {
        device.X = x;
        device.Y = y;
        device.Rotation = rotation;
        device.Scale = scale;
        Devices.SaveDevice(device);
    }

    // Records the placement of each device the moment the surface attaches it
    private List<Placement> CapturePlacementWhenAttached()
    {
        List<Placement> placements = [];
        Surface.DevicesChanged += (_, e) =>
        {
            foreach (IRGBDevice device in e.Added)
                placements.Add(new Placement(device.Location, device.Rotation.Degrees, device.Scale.Horizontal));
        };
        return placements;
    }

    private readonly record struct Placement(Point Location, float Rotation, float Scale);
}
