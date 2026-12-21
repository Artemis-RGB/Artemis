using System;

namespace Artemis.Core.Services;

/// <summary>
///     Provides data about a service on the local network that was found, changed or lost
/// </summary>
public class NetworkServiceEventArgs : EventArgs
{
    internal NetworkServiceEventArgs(DiscoveredNetworkService service)
    {
        Service = service;
    }

    /// <summary>
    ///     Gets the service, for a lost service as it was last announced
    /// </summary>
    public DiscoveredNetworkService Service { get; }
}
