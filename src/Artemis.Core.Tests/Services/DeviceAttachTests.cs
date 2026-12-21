using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     The device service attaches enabled devices to the surface and leaves disabled ones alone, so only enabled devices
///     get written. RGB.NET doesn't write devices that never got a frame either, also not when they come back.
/// </summary>
public class DeviceAttachTests : ServiceTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private IDeviceService Devices => Resolve<IDeviceService>();
    private RGBSurface Surface => Resolve<IRenderService>().Surface;

    [Fact]
    public void EnabledDevices_AreAttached()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);

        Devices.Devices.ShouldAllBe(d => d.RgbDevice.Surface == Surface);
        Surface.Devices.Length.ShouldBe(2);
    }

    [Fact]
    public void ADeviceArrivingWhileTheProviderRuns_IsAttachedBeforeItIsAnnounced()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi);
        RGBSurface? surfaceWhenAdded = null;
        Devices.DeviceAdded += (_, e) => surfaceWhenAdded = e.Device.RgbDevice.Surface;

        provider.AddDevice(DeviceLayoutSerializer.Load(TestLayouts.SmallLedStrip));

        Wait.Until(() => Devices.Devices.Count == 2, Timeout).ShouldBeTrue();
        WaitForDeviceService();
        surfaceWhenAdded.ShouldBeSameAs(Surface);
    }

    [Fact]
    public void ADisabledDevice_IsNotAttachedAndNotWritten()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        (ArtemisDevice keyboard, ArtemisDevice strip) = GetDevices();

        Devices.DisableDevice(strip);

        strip.RgbDevice.Surface.ShouldBeNull();
        Surface.Devices.ShouldNotContain(strip.RgbDevice);
        RenderUntilWritten(provider, keyboard);
        Writes(provider, strip).ShouldBeEmpty();
    }

    [Fact]
    public void EnablingADevice_AttachesItAndWritesIt()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        (_, ArtemisDevice strip) = GetDevices();
        Devices.DisableDevice(strip);

        Devices.EnableDevice(strip);

        strip.RgbDevice.Surface.ShouldBeSameAs(Surface);
        RenderUntilWritten(provider, strip);
    }

    [Fact]
    public void DisablingADevice_DetachesItAndStopsWritingIt()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        (ArtemisDevice keyboard, ArtemisDevice strip) = GetDevices();
        RenderUntilWritten(provider, strip);

        Devices.DisableDevice(strip);
        provider.LastRgbDeviceProvider!.ClearWrites();

        strip.RgbDevice.Surface.ShouldBeNull();
        RenderUntilWritten(provider, keyboard);
        Writes(provider, strip).ShouldBeEmpty();
    }

    [Fact]
    public void ADisabledDevice_StaysDetachedAndIsNotWrittenWhenItDisconnectsAndComesBack()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        (ArtemisDevice keyboard, ArtemisDevice strip) = GetDevices();
        Devices.DisableDevice(strip);
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;

        rgbDeviceProvider.SimulateDepart(strip.RgbDevice.Id);
        Wait.Until(() => strip.RgbDevice.ConnectionState == DeviceConnectionState.Disconnected, Timeout).ShouldBeTrue();
        provider.ReturnDevice(1);
        Wait.Until(() => strip.RgbDevice.ConnectionState == DeviceConnectionState.Connected, Timeout).ShouldBeTrue();
        WaitForDeviceService();

        Devices.Devices.ShouldContain(strip);
        strip.RgbDevice.Surface.ShouldBeNull();
        RenderUntilWritten(provider, keyboard);
        Writes(provider, strip).ShouldBeEmpty();
    }

    [Fact]
    public void ADisabledDevice_StaysDetachedWhenItIsRemovedAndComesBack()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        (ArtemisDevice keyboard, ArtemisDevice strip) = GetDevices();
        Devices.DisableDevice(strip);
        DebugDeviceProvider rgbDeviceProvider = provider.LastRgbDeviceProvider!;

        rgbDeviceProvider.SimulateDepart(strip.RgbDevice.Id);
        Wait.Until(() => strip.RgbDevice.ConnectionState == DeviceConnectionState.Disconnected, Timeout).ShouldBeTrue();
        rgbDeviceProvider.Remove(strip.RgbDevice).ShouldBeTrue();
        Wait.Until(() => Devices.Devices.Count == 1, Timeout).ShouldBeTrue();
        provider.ReturnDevice(1);
        Wait.Until(() => Devices.Devices.Count == 2, Timeout).ShouldBeTrue();
        WaitForDeviceService();

        // A new Artemis device for now, its stored settings keep it disabled
        ArtemisDevice returned = Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe);
        returned.ShouldNotBeSameAs(strip);
        returned.IsEnabled.ShouldBeFalse();
        returned.RgbDevice.Surface.ShouldBeNull();
        RenderUntilWritten(provider, keyboard);
        Writes(provider, returned).ShouldBeEmpty();
    }

    [Fact]
    public void DisablingTheDeviceProvider_DetachesItsDevices()
    {
        TestDeviceProvider provider = AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.SmallLedStrip);
        List<IRGBDevice> rgbDevices = Devices.Devices.Select(d => d.RgbDevice).ToList();

        DisableFeature(provider);

        rgbDevices.ShouldAllBe(d => d.Surface == null);
        Surface.Devices.ShouldBeEmpty();
    }

    private (ArtemisDevice Keyboard, ArtemisDevice Strip) GetDevices()
    {
        return (Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.Keyboard), Devices.Devices.Single(d => d.DeviceType == RGBDeviceType.LedStripe));
    }

    private static IReadOnlyCollection<RecordedWrite> Writes(TestDeviceProvider provider, ArtemisDevice device)
    {
        return provider.LastRgbDeviceProvider!.GetWrites(device.RgbDevice.Id);
    }

    // Renders frames that write every LED of the attached devices until the device got written, writing happens on
    // RGB.NET's own threads
    private void RenderUntilWritten(TestDeviceProvider provider, ArtemisDevice device)
    {
        Wait.Until(() =>
        {
            Surface.Update(UpdateFlags.FlushLeds);
            return Writes(provider, device).Count > 0;
        }, Timeout).ShouldBeTrue();
    }
}
