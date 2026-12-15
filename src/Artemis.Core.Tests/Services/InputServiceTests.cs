using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;
using Artemis.Core.Tests.Infrastructure.Services;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     Which device the input service assigns input to while devices come, go, get enabled and get disabled.
/// </summary>
public class InputServiceTests : ServiceTestBase
{
    private readonly TestInputProvider _inputProvider = new();

    public InputServiceTests()
    {
        // Like in the app, the input service exists before device providers add their devices
        Input = Resolve<IInputService>();
    }

    private IInputService Input { get; }
    private IDeviceService Devices => Resolve<IDeviceService>();

    [Fact]
    public void SingleKeyboard_ReceivesInputWithoutIdentification()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);

        Input.GetDeviceByIdentifier(_inputProvider, "unknown", InputDeviceType.Keyboard).ShouldBeSameAs(Devices.Devices.Single());
        Input.GetDeviceByIdentifier(_inputProvider, "unknown", InputDeviceType.Mouse).ShouldBeNull();
    }

    [Fact]
    public void DevicesPresentWhenTheServiceStarts_ReceiveInput()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);

        // A new input service on the same devices, like one created after the device providers loaded
        InputService input = new(Services.Resolve<Serilog.ILogger>(), Devices);

        input.GetDeviceByIdentifier(_inputProvider, "unknown", InputDeviceType.Keyboard).ShouldBeSameAs(Devices.Devices.Single());
    }

    [Fact]
    public void DisabledKeyboard_ReceivesNoInputUntilEnabledAgain()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi);
        ArtemisDevice keyboard = Devices.Devices.Single();

        Devices.DisableDevice(keyboard);
        Input.GetDeviceByIdentifier(_inputProvider, "unknown", InputDeviceType.Keyboard).ShouldBeNull();

        Devices.EnableDevice(keyboard);
        Input.GetDeviceByIdentifier(_inputProvider, "unknown", InputDeviceType.Keyboard).ShouldBeSameAs(keyboard);
    }

    [Fact]
    public void IdentifiedKeyboard_ReceivesItsInput()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.KeyboardIso);
        ArtemisDevice second = Identify(Devices.Devices.ElementAt(1), "second");

        Input.GetDeviceByIdentifier(_inputProvider, "second", InputDeviceType.Keyboard).ShouldBeSameAs(second);
        // Served from the cache the second time
        Input.GetDeviceByIdentifier(_inputProvider, "second", InputDeviceType.Keyboard).ShouldBeSameAs(second);
        // Unknown identifiers go to the first keyboard
        Input.GetDeviceByIdentifier(_inputProvider, "unknown", InputDeviceType.Keyboard).ShouldBeSameAs(Devices.Devices.ElementAt(0));
    }

    [Fact]
    public void DisablingAnIdentifiedKeyboard_SendsItsInputToTheOtherKeyboard()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.KeyboardIso);
        ArtemisDevice first = Devices.Devices.ElementAt(0);
        ArtemisDevice second = Identify(Devices.Devices.ElementAt(1), "second");
        Input.GetDeviceByIdentifier(_inputProvider, "second", InputDeviceType.Keyboard).ShouldBeSameAs(second);

        Devices.DisableDevice(second);

        // The cached match of the disabled keyboard is gone, the only enabled keyboard gets everything
        Input.GetDeviceByIdentifier(_inputProvider, "second", InputDeviceType.Keyboard).ShouldBeSameAs(first);
    }

    [Fact]
    public void DisablingTheFirstKeyboard_MakesTheNextOneTheFallback()
    {
        AddDeviceProvider(TestLayouts.KeyboardAnsi, TestLayouts.KeyboardIso);
        ArtemisDevice first = Devices.Devices.ElementAt(0);
        ArtemisDevice second = Devices.Devices.ElementAt(1);
        Identify(first, "first");

        Devices.DisableDevice(first);

        Input.GetDeviceByIdentifier(_inputProvider, "first", InputDeviceType.Keyboard).ShouldBeSameAs(second);
        Input.GetDeviceByIdentifier(_inputProvider, "unknown", InputDeviceType.Keyboard).ShouldBeSameAs(second);
    }

    private ArtemisDevice Identify(ArtemisDevice device, string identifier)
    {
        device.InputIdentifiers.Add(new ArtemisDeviceInputIdentifier(_inputProvider.ProviderName, identifier));
        Input.BustIdentifierCache();
        return device;
    }

    public override void Dispose()
    {
        _inputProvider.Dispose();
        base.Dispose();
    }
}
