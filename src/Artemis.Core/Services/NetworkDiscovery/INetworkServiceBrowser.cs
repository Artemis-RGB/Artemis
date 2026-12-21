using System;
using System.Collections.Generic;

namespace Artemis.Core.Services;

/// <summary>
///     Looks for services of one type on the local network until it is disposed, see <see cref="INetworkDiscoveryService.Browse" />.
///     <para>
///         The events are raised on a background thread, post to the UI thread to update a view.
///     </para>
/// </summary>
public interface INetworkServiceBrowser : IDisposable
{
    /// <summary>
    ///     Gets the DNS-SD service type the browser looks for, for example <c>_wled._tcp</c>
    /// </summary>
    string ServiceType { get; }

    /// <summary>
    ///     Gets the services found so far that are still announced
    /// </summary>
    IReadOnlyList<DiscoveredNetworkService> Services { get; }

    /// <summary>
    ///     Occurs when a service was found
    /// </summary>
    event EventHandler<NetworkServiceEventArgs>? ServiceFound;

    /// <summary>
    ///     Occurs when the address, port or properties of a found service changed
    /// </summary>
    event EventHandler<NetworkServiceEventArgs>? ServiceChanged;

    /// <summary>
    ///     Occurs when a found service is no longer announced, for example because the device was switched off
    /// </summary>
    event EventHandler<NetworkServiceEventArgs>? ServiceLost;
}
