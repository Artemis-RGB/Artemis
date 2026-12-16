using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Artemis.Core.DeviceProviders;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using RGB.NET.Layout;

namespace Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;

/// <summary>
///     A device provider feature whose RGB.NET provider only finds devices when it enumerates them, like providers that
///     aren't told about new devices (Asus, MSI). A device added while it runs only shows up after a rescan.
/// </summary>
public class EnumeratingDeviceProvider : DeviceProvider
{
    private static int _instances;

    private readonly Lock _lock = new();
    private ImmutableArray<Descriptor> _present = [];

    public EnumeratingDeviceProvider()
    {
        // Device IDs contain the name of their provider, a surface only accepts one provider of each name
        Name = $"Enumerating {Interlocked.Increment(ref _instances)}";
    }

    /// <summary>
    ///     Gets the name of the RGB.NET provider
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the number of times the devices were enumerated, the first one included
    /// </summary>
    public int Enumerations
    {
        get
        {
            lock (_lock)
                return field;
        }
        private set;
    }

    /// <summary>
    ///     Gets or sets how long the RGB.NET provider takes to disconnect when it stops, like a vendor SDK that's slow to let
    ///     go
    /// </summary>
    public TimeSpan StopDelay { get; set; }

    /// <summary>
    ///     Gets or sets the problem the next RGB.NET provider fails to start with, like a missing SDK
    /// </summary>
    public ProviderProblemKind? FailNextStart { get; set; }

    /// <summary>
    ///     Restarts the RGB.NET provider, like a plugin does after its settings changed
    /// </summary>
    public Task Restart()
    {
        return RestartAsync();
    }

    /// <summary>
    ///     Adds a device simulated from the provided layout. The provider finds it the next time it enumerates its devices.
    /// </summary>
    public void AddDevice(DeviceLayout layout)
    {
        lock (_lock)
            _present = _present.Add(new Descriptor(new DeviceId(Name, $"Device {_present.Length}"), layout));
    }

    protected override IRGBDeviceProvider CreateRgbDeviceProvider(DeviceProviderContext context)
    {
        ProviderProblemKind? failStart = FailNextStart;
        FailNextStart = null;
        return new RgbProvider(this, context.Configure(new RGBDeviceProviderOptions()), context, failStart);
    }

    private ImmutableArray<Descriptor> Enumerate()
    {
        lock (_lock)
        {
            Enumerations++;
            return _present;
        }
    }

    private sealed record Descriptor(DeviceId Id, DeviceLayout Layout) : DeviceDescriptor(Id, Layout.Type, Layout.Vendor ?? "Test", Layout.Model ?? "Enumerated");

    private sealed class RgbProvider(EnumeratingDeviceProvider feature, RGBDeviceProviderOptions options, DeviceProviderContext context, ProviderProblemKind? failStart)
        : RGBDeviceProvider<RGBDeviceProviderOptions, Descriptor>(feature.Name, options, context.LoggerFactory)
    {
        protected override ValueTask ConnectSessionAsync(CancellationToken cancellationToken)
        {
            if (failStart != null)
                throw new RGBDeviceException("The simulated start failed") {Kind = failStart.Value};
            return ValueTask.CompletedTask;
        }

        protected override async ValueTask DisconnectSessionAsync(CancellationToken cancellationToken) => await Task.Delay(feature.StopDelay, CancellationToken.None);

        protected override IDeviceWatcher<Descriptor> CreateWatcher() => new Watcher(feature);

        protected override RGBDevice CreateDevice(Descriptor descriptor) => new Device(descriptor, new Queue(GetUpdateLoop()));
    }

    // Reports the devices present at the moment it's asked, a rescan asks again
    private sealed class Watcher(EnumeratingDeviceProvider feature) : DeviceWatcher<Descriptor>
    {
        protected override async IAsyncEnumerable<DeviceEvent<Descriptor>> WatchCoreAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            yield return new DeviceEvent<Descriptor>.Snapshot(feature.Enumerate());
        }
    }

    private sealed class Device(Descriptor descriptor, Queue queue) : RGBDevice<DeviceInfo, LedId>(descriptor.Id, new DeviceInfo(descriptor), queue)
    {
        protected override void InitializeLeds(LedCollection.Builder leds) => descriptor.Layout.ApplyTo(leds, new LayoutApplyOptions {CreateMissingLeds = true});

        protected override bool TryResolveKey(LedId id, out LedId key)
        {
            key = id;
            return true;
        }
    }

    private sealed class DeviceInfo(Descriptor descriptor) : IRGBDeviceInfo
    {
        public RGBDeviceType DeviceType { get; } = descriptor.DeviceType;
        public string DeviceName { get; } = $"{descriptor.Manufacturer} {descriptor.Model}";
        public string Manufacturer { get; } = descriptor.Manufacturer;
        public string Model { get; } = descriptor.Model;
    }

    private sealed class Queue(DeviceUpdateLoop loop) : UpdateQueue<LedId>(loop)
    {
        protected override UpdateResult Update(in UpdateBatch<LedId> batch) => UpdateResult.Ok;
    }
}
