using Artemis.Core.DeviceProviders;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using RGB.NET.Layout;
using RgbKeyboardLayoutType = RGB.NET.Core.KeyboardLayoutType;

namespace Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;

/// <summary>
///     A device provider feature that provides devices simulated from layout files by RGB.NET's debug provider. The devices
///     go through the same update path as real devices, only the write to the hardware is left out.
///     <para>
///         Enabled through the plugin management service it works like a device provider plugin: every enable creates a new
///         RGB.NET provider with the devices added so far, see <see cref="AddDevice" />. Tests that don't use the Artemis
///         services create devices with <see cref="CreateDevice" /> instead.
///     </para>
/// </summary>
public class TestDeviceProvider : DeviceProvider
{
    private static readonly TimeSpan DeviceTimeout = TimeSpan.FromSeconds(10);
    private static int _instances;

    private readonly List<SimulatedDevice> _devices = [];
    private DebugDeviceProvider? _standaloneProvider;

    public TestDeviceProvider()
    {
        // Device IDs contain the name of their provider, a surface only accepts one provider of each name
        Name = $"Test {Interlocked.Increment(ref _instances)}";
        // Layouts in the real User Layouts folder would win over the ones of a test, look in an empty folder instead
        UserLayoutsFolder = Path.Combine(Path.GetTempPath(), "Artemis.Core.Tests", "No user layouts");
    }

    /// <summary>
    ///     Gets the name of the RGB.NET provider
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the number of RGB.NET providers created so far, one per enable
    /// </summary>
    public int CreatedProviders { get; private set; }

    /// <summary>
    ///     Gets the context the last RGB.NET provider was created with
    /// </summary>
    public DeviceProviderContext? LastContext { get; private set; }

    /// <summary>
    ///     Gets the last RGB.NET provider created, also after the feature let go of it
    /// </summary>
    public DebugDeviceProvider? LastRgbDeviceProvider { get; private set; }

    /// <summary>
    ///     Gets or sets a boolean indicating whether the next RGB.NET provider can't reach its devices when it starts, like a
    ///     vendor service that isn't running
    /// </summary>
    public bool FailNextStart { get; set; }

    /// <summary>
    ///     Gets the number of times the plugin's <see cref="Enable" /> was called
    /// </summary>
    public int EnableCalls { get; private set; }

    /// <summary>
    ///     Gets the number of times the plugin's <see cref="Disable" /> was called
    /// </summary>
    public int DisableCalls { get; private set; }

    /// <summary>
    ///     The legacy identifiers <see cref="GetLegacyIdentifiers" /> returns, like a plugin whose devices were named
    ///     differently before RGB.NET 4
    /// </summary>
    public Func<IRGBDevice, IEnumerable<string>>? LegacyIdentifiers { get; set; }

    /// <summary>
    ///     The layout file name <see cref="GetDeviceLayoutName" /> returns, like a plugin naming layouts differently than
    ///     after the model
    /// </summary>
    public Func<ArtemisDevice, string>? LayoutName { get; set; }

    /// <summary>
    ///     The logical layout <see cref="GetLogicalLayout" /> returns, like a plugin that knows it better than RGB.NET. For
    ///     devices it returns <see langword="null" /> for, the one RGB.NET reports is used
    /// </summary>
    public Func<IRGBDevice, string?>? LogicalLayouts { get; set; }

    /// <summary>
    ///     The physical layout <see cref="GetPhysicalLayout" /> returns, like a plugin that knows it better than RGB.NET. For
    ///     devices it returns <see cref="KeyboardLayoutType.Unknown" /> for, the one RGB.NET reports is used
    /// </summary>
    public Func<IRGBDevice, KeyboardLayoutType>? PhysicalLayouts { get; set; }

    /// <summary>
    ///     Gets or sets whether Artemis turns off the LEDs before the provider stops until the setting is changed, see
    ///     <see cref="DeviceProvider.TurnOffLedsOnStop" />
    /// </summary>
    public bool TurnOffLeds { get; set; }

    /// <summary>
    ///     Gets or sets the minimum time between two writes to a device of the next RGB.NET provider, like a device that can
    ///     only be written a few times a second
    /// </summary>
    public TimeSpan? MinUpdateInterval { get; set; }

    /// <inheritdoc />
    protected override bool TurnOffLedsOnStopDefault => TurnOffLeds;

    /// <inheritdoc />
    public override IEnumerable<string> GetLegacyIdentifiers(IRGBDevice device)
    {
        return LegacyIdentifiers?.Invoke(device) ?? base.GetLegacyIdentifiers(device);
    }

    /// <inheritdoc />
    public override string? GetLogicalLayout(IRGBDevice keyboard)
    {
        return LogicalLayouts?.Invoke(keyboard) ?? base.GetLogicalLayout(keyboard);
    }

    /// <inheritdoc />
    public override KeyboardLayoutType GetPhysicalLayout(IRGBDevice keyboard)
    {
        KeyboardLayoutType physicalLayout = PhysicalLayouts?.Invoke(keyboard) ?? KeyboardLayoutType.Unknown;
        return physicalLayout != KeyboardLayoutType.Unknown ? physicalLayout : base.GetPhysicalLayout(keyboard);
    }

    /// <inheritdoc />
    public override string GetDeviceLayoutName(ArtemisDevice device)
    {
        return LayoutName?.Invoke(device) ?? base.GetDeviceLayoutName(device);
    }

    /// <summary>
    ///     Restarts the RGB.NET provider, like a plugin does after its settings changed
    /// </summary>
    public Task Restart()
    {
        return RestartAsync();
    }

    public override void Enable()
    {
        EnableCalls++;
    }

    public override void Disable()
    {
        DisableCalls++;
    }

    /// <summary>
    ///     Adds a device simulated from the provided layout. It shows up when the provider is enabled, or right away if it
    ///     already runs.
    /// </summary>
    /// <returns>The ID the device gets</returns>
    public DeviceId? AddDevice(DeviceLayout layout)
    {
        _devices.Add(new SimulatedDevice(layout));
        return ReturnDevice(_devices.Count - 1);
    }

    /// <summary>
    ///     Lets the device added at the given index arrive with different LEDs while it's present, RGB.NET replaces it with a
    ///     new device object with the same ID
    /// </summary>
    public DeviceId? ReplaceDevice(int index, DeviceLayout layout)
    {
        _devices[index] = _devices[index] with {Layout = layout};
        return ReturnDevice(index);
    }

    /// <summary>
    ///     Lets the device added at the given index arrive again with the same ID, after it departed or was removed
    /// </summary>
    public DeviceId? ReturnDevice(int index)
    {
        return RgbDeviceProvider is DebugDeviceProvider provider ? Arrive(provider, index) : null;
    }

    /// <summary>
    ///     Creates a device simulated from the provided layout on an RGB.NET provider of its own, without enabling the feature
    ///     or using the device service, and waits for it.
    /// </summary>
    public IRGBDevice CreateDevice(DeviceLayout layout)
    {
        return CreateDevice(new SimulatedDevice(layout));
    }

    /// <summary>
    ///     Creates a keyboard simulated from the provided layout like <see cref="CreateDevice(DeviceLayout)" />, which reports
    ///     the provided physical and logical layout like a keyboard of a provider whose SDK tells them
    /// </summary>
    /// <param name="layout">The layout of the keyboard, the variant of the physical layout is used</param>
    /// <param name="physicalLayout">The physical layout the keyboard reports</param>
    /// <param name="logicalLayout">The logical layout the keyboard reports, <see langword="null" /> if it can't tell</param>
    public IRGBDevice CreateKeyboard(DeviceLayout layout, RgbKeyboardLayoutType physicalLayout, string? logicalLayout)
    {
        return CreateDevice(new SimulatedDevice(layout, physicalLayout, logicalLayout));
    }

    private IRGBDevice CreateDevice(SimulatedDevice device)
    {
        _standaloneProvider ??= new DebugDeviceProvider(new DebugDeviceProviderOptions {Name = Name});
        _devices.Add(device);
        DeviceId id = Arrive(_standaloneProvider, _devices.Count - 1);
        if (_standaloneProvider.State == ProviderState.Stopped)
            _standaloneProvider.StartAsync().GetAwaiter().GetResult();

        return Wait.Until(() => _standaloneProvider.Devices.FirstOrDefault(d => d.Id == id), DeviceTimeout)
               ?? throw new TimeoutException($"The device {id} did not show up within {DeviceTimeout}");
    }

    protected override IRGBDeviceProvider CreateRgbDeviceProvider(DeviceProviderContext context)
    {
        CreatedProviders++;
        LastContext = context;

        // Writes are recorded so tests can check which devices got written
        DebugDeviceProvider provider = new(context.Configure(new DebugDeviceProviderOptions {Name = Name, RecordWrites = true, MinUpdateInterval = MinUpdateInterval}), context.LoggerFactory);
        for (int i = 0; i < _devices.Count; i++)
            Arrive(provider, i);
        if (FailNextStart)
        {
            FailNextStart = false;
            provider.SimulateSessionLost();
        }

        LastRgbDeviceProvider = provider;
        return provider;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _standaloneProvider?.Dispose();
            _standaloneProvider = null;
        }

        base.Dispose(disposing);
    }

    private DeviceId Arrive(DebugDeviceProvider provider, int index)
    {
        SimulatedDevice device = _devices[index];
        return device.PhysicalLayout is { } physicalLayout
            ? provider.SimulateArrive(device.Layout, GetHardwareKey(index), physicalLayout, device.LogicalLayout)
            : provider.SimulateArrive(device.Layout, GetHardwareKey(index));
    }

    private static string GetHardwareKey(int index)
    {
        return $"Device {index}";
    }

    /// <summary>
    ///     A device the provider simulates, keyboards that report their layouts have a physical layout
    /// </summary>
    private sealed record SimulatedDevice(DeviceLayout Layout, RgbKeyboardLayoutType? PhysicalLayout = null, string? LogicalLayout = null);
}
