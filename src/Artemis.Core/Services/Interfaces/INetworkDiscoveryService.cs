using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Artemis.Core.Services;

/// <summary>
///     A service that finds devices on the local network that announce themselves through multicast DNS (mDNS, also known as
///     Bonjour or Zeroconf), for example WLED or Nanoleaf controllers.
/// </summary>
public interface INetworkDiscoveryService : IArtemisService
{
    /// <summary>
    ///     Starts looking for services of the provided type and keeps the list of found services up to date until the browser
    ///     is disposed. Use it for a list that stays visible, like a scan panel in a settings dialog.
    /// </summary>
    /// <param name="serviceType">The DNS-SD service type, for example <c>_wled._tcp</c>. A trailing <c>.local</c> is ignored</param>
    /// <returns>The browser, dispose it to stop looking</returns>
    /// <exception cref="ArgumentException">The service type isn't a valid DNS-SD service type</exception>
    INetworkServiceBrowser Browse(string serviceType);

    /// <summary>
    ///     Looks for services of the provided type for the provided time and returns what was found.
    /// </summary>
    /// <param name="serviceType">The DNS-SD service type, for example <c>_wled._tcp</c>. A trailing <c>.local</c> is ignored</param>
    /// <param name="duration">How long to look, devices usually answer within a second</param>
    /// <param name="cancellationToken">Stops looking early, the services found so far are returned</param>
    /// <exception cref="ArgumentException">The service type isn't a valid DNS-SD service type</exception>
    Task<IReadOnlyList<DiscoveredNetworkService>> DiscoverAsync(string serviceType, TimeSpan duration, CancellationToken cancellationToken = default);
}
