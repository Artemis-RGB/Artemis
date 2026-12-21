using System.Collections.Immutable;
using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;
using RGB.NET.Core;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Which LED of a keyboard a pressed key belongs to.
/// </summary>
public class InputKeyUtilitiesTests : ServiceTestBase
{
    private IDeviceService Devices => Resolve<IDeviceService>();

    [Fact]
    public void F13_IsTheF13Led()
    {
        ArtemisDevice keyboard = AddKeyboard("Keyboard_F13", "Keyboard_Custom17");

        InputKeyUtilities.GetLedFromKeyboardKey(keyboard, KeyboardKey.F13, false)!.RgbLed.Id.ShouldBe(LedId.Keyboard_F13);
        InputKeyUtilities.GetLedFromKeyboardKey(keyboard, KeyboardKey.F24, false).ShouldBeNull();
    }

    [Fact]
    public void F13ToF24_FallBackToTheCustomLedsArtemisUsedBefore()
    {
        ArtemisDevice keyboard = AddKeyboard("Keyboard_Custom17", "Keyboard_Custom28");

        InputKeyUtilities.GetLedFromKeyboardKey(keyboard, KeyboardKey.F13, false)!.RgbLed.Id.ShouldBe(LedId.Keyboard_Custom17);
        InputKeyUtilities.GetLedFromKeyboardKey(keyboard, KeyboardKey.F24, false)!.RgbLed.Id.ShouldBe(LedId.Keyboard_Custom28);
    }

    [Fact]
    public void InputMappingsOfTheCustomLeds_StillApplyToF13()
    {
        ArtemisDevice keyboard = AddKeyboard("Keyboard_Custom17", "Keyboard_Custom1");
        keyboard.InputMappings[keyboard.GetLed(LedId.Keyboard_Custom17, false)!] = keyboard.GetLed(LedId.Keyboard_Custom1, false)!;

        InputKeyUtilities.GetLedFromKeyboardKey(keyboard, KeyboardKey.F13, true)!.RgbLed.Id.ShouldBe(LedId.Keyboard_Custom1);
        InputKeyUtilities.GetLedFromKeyboardKey(keyboard, KeyboardKey.F13, false)!.RgbLed.Id.ShouldBe(LedId.Keyboard_Custom17);
    }

    [Fact]
    public void Backslash_IsTheNonUsTildeOnIsoKeyboards()
    {
        ArtemisDevice keyboard = AddKeyboard("Keyboard_Backslash", "Keyboard_NonUsTilde");

        keyboard.PhysicalLayout = KeyboardLayoutType.ANSI;
        InputKeyUtilities.GetLedFromKeyboardKey(keyboard, KeyboardKey.OemPipe, false)!.RgbLed.Id.ShouldBe(LedId.Keyboard_Backslash);

        keyboard.PhysicalLayout = KeyboardLayoutType.ISO;
        InputKeyUtilities.GetLedFromKeyboardKey(keyboard, KeyboardKey.OemPipe, false)!.RgbLed.Id.ShouldBe(LedId.Keyboard_NonUsTilde);
    }

    private ArtemisDevice AddKeyboard(params string[] ledIds)
    {
        TestDeviceProvider provider = new();
        provider.AddDevice(new DeviceLayout
        {
            Type = RGBDeviceType.Keyboard,
            Vendor = "Artemis",
            Model = "Input keyboard",
            Width = 20 * ledIds.Length,
            Height = 20,
            Leds = ledIds.Select((id, i) => new LedLayout {Id = id, X = 20 * i, Width = 19, Height = 19}).ToImmutableArray()
        });
        EnableFeature(provider);
        return Devices.Devices.Single();
    }
}
