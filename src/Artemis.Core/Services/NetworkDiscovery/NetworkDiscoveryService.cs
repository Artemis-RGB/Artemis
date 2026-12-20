using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace Artemis.Core.Services;

internal partial class NetworkDiscoveryService : INetworkDiscoveryService
{
    private readonly ILogger _logger;

    public NetworkDiscoveryService(ILogger logger)
    {
        _logger = logger;
    }

    public INetworkServiceBrowser Browse(string serviceType)
    {
        return new NetworkServiceBrowser(NormalizeServiceType(serviceType), _logger);
    }

    public async Task<IReadOnlyList<DiscoveredNetworkService>> DiscoverAsync(string serviceType, TimeSpan duration, CancellationToken cancellationToken = default)
    {
        using INetworkServiceBrowser browser = Browse(serviceType);
        try
        {
            await Task.Delay(duration, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Return what was found so far
        }

        return browser.Services;
    }

    // "_wled._tcp", also accepted with ".local" or a trailing dot. RFC 6763 section 7.2: the service name has at most 15 characters
    internal static string NormalizeServiceType(string serviceType)
    {
        ArgumentNullException.ThrowIfNull(serviceType);

        string normalized = serviceType.Trim().TrimEnd('.');
        if (normalized.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
            normalized = normalized[..^".local".Length];

        if (!ServiceTypeRegex().IsMatch(normalized))
            throw new ArgumentException($"'{serviceType}' is not a DNS-SD service type like '_http._tcp'", nameof(serviceType));
        return normalized.ToLowerInvariant();
    }

    [GeneratedRegex(@"^_[A-Za-z0-9](?:[A-Za-z0-9-]{0,13}[A-Za-z0-9])?\._(?:tcp|udp)$", RegexOptions.IgnoreCase)]
    private static partial Regex ServiceTypeRegex();
}
