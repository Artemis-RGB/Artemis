using System.Collections.Immutable;
using Artemis.Core.DeviceProviders;
using RGB.NET.Core;
using RGB.NET.Core.Provider;

namespace Artemis.Core.Tests.Infrastructure.Plugins.DeviceProviders;

/// <summary>
///     A device provider whose RGB.NET provider can't connect, it throws the given exception every time it tries. RGB.NET
///     turns the exception into a problem, a <see cref="DllNotFoundException" /> for example into
///     <see cref="ProviderProblemKind.SdkNotFound" />.
/// </summary>
public class FailingTestDeviceProvider(Func<Exception> createException) : DeviceProvider
{
    private static int _instances;

    private readonly string _name = $"Failing test {Interlocked.Increment(ref _instances)}";

    /// <summary>
    ///     Gets the last RGB.NET provider created, also after the feature let go of it
    /// </summary>
    public IRGBDeviceProvider? LastRgbDeviceProvider { get; private set; }

    protected override IRGBDeviceProvider CreateRgbDeviceProvider(DeviceProviderContext context)
    {
        LastRgbDeviceProvider = new FailingRgbDeviceProvider(_name, context.Configure(new RGBDeviceProviderOptions()), createException);
        return LastRgbDeviceProvider;
    }

    private sealed class FailingRgbDeviceProvider(string name, RGBDeviceProviderOptions options, Func<Exception> createException)
        : RGBDeviceProvider<RGBDeviceProviderOptions, Descriptor>(name, options)
    {
        protected override ValueTask ConnectSessionAsync(CancellationToken cancellationToken)
        {
            throw createException();
        }

        protected override ValueTask DisconnectSessionAsync(CancellationToken cancellationToken)
        {
            return ValueTask.CompletedTask;
        }

        protected override IDeviceWatcher<Descriptor> CreateWatcher()
        {
            return new StaticWatcher<Descriptor>(ImmutableArray<Descriptor>.Empty);
        }

        protected override RGBDevice CreateDevice(Descriptor descriptor)
        {
            throw new NotSupportedException();
        }
    }

    private sealed record Descriptor(DeviceId Id) : DeviceDescriptor(Id, RGBDeviceType.Unknown, "Artemis", "Failing test device");
}
