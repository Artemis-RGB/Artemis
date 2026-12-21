using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using Serilog;
using Tmds.MDns;

namespace Artemis.Core.Services;

internal sealed class NetworkServiceBrowser : INetworkServiceBrowser
{
    private readonly ServiceBrowser? _browser;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();

    // A device is announced on every network interface it's reachable through, those announcements are merged by instance name
    private readonly Dictionary<string, List<Announcement>> _announcements = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DiscoveredNetworkService> _services = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<DiscoveredNetworkService> _snapshot = [];
    private bool _disposed;

    internal NetworkServiceBrowser(string serviceType, ILogger logger, bool start = true)
    {
        ServiceType = serviceType;
        _logger = logger;
        if (!start)
            return;

        _browser = new ServiceBrowser();
        _browser.ServiceAdded += (_, e) => OnAnnounced(Announcement.From(e.Announcement));
        _browser.ServiceChanged += (_, e) => OnAnnounced(Announcement.From(e.Announcement));
        _browser.ServiceRemoved += (_, e) => OnRemoved(Announcement.From(e.Announcement));
        // Without a synchronization context the events are raised on the browser's own thread
        _browser.StartBrowse(serviceType, false);
    }

    public string ServiceType { get; }

    public IReadOnlyList<DiscoveredNetworkService> Services => _snapshot;

    public event EventHandler<NetworkServiceEventArgs>? ServiceFound;
    public event EventHandler<NetworkServiceEventArgs>? ServiceChanged;
    public event EventHandler<NetworkServiceEventArgs>? ServiceLost;

    internal void OnAnnounced(Announcement announcement)
    {
        DiscoveredNetworkService service;
        bool found;
        lock (_lock)
        {
            if (_disposed)
                return;

            if (!_announcements.TryGetValue(announcement.Instance, out List<Announcement>? announcements))
            {
                announcements = [];
                _announcements.Add(announcement.Instance, announcements);
            }

            // A changed announcement replaces the one of the same interface
            announcements.RemoveAll(a => a.InterfaceId == announcement.InterfaceId);
            announcements.Add(announcement);

            service = Merge(announcements);
            found = !_services.TryGetValue(announcement.Instance, out DiscoveredNetworkService? previous);
            if (!found && IsSame(previous!, service))
                return;

            _services[announcement.Instance] = service;
            _snapshot = _services.Values.ToList();
        }

        if (found)
            _logger.Debug("Found {Service} on the network", service);
        (found ? ServiceFound : ServiceChanged)?.Invoke(this, new NetworkServiceEventArgs(service));
    }

    internal void OnRemoved(Announcement announcement)
    {
        DiscoveredNetworkService? service;
        bool lost;
        lock (_lock)
        {
            if (_disposed || !_announcements.TryGetValue(announcement.Instance, out List<Announcement>? announcements))
                return;

            announcements.RemoveAll(a => a.InterfaceId == announcement.InterfaceId);
            lost = announcements.Count == 0;
            if (lost)
            {
                _announcements.Remove(announcement.Instance);
                _services.Remove(announcement.Instance, out service);
            }
            else
            {
                // Still reachable through another interface
                service = Merge(announcements);
                _services[announcement.Instance] = service;
            }

            _snapshot = _services.Values.ToList();
        }

        if (service == null)
            return;
        if (lost)
            _logger.Debug("Lost {Service} on the network", service);
        (lost ? ServiceLost : ServiceChanged)?.Invoke(this, new NetworkServiceEventArgs(service));
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
                return;
            _disposed = true;
        }

        try
        {
            _browser?.StopBrowse();
        }
        catch (Exception e)
        {
            _logger.Warning(e, "Failed to stop looking for {ServiceType} on the network", ServiceType);
        }
    }

    private DiscoveredNetworkService Merge(List<Announcement> announcements)
    {
        Announcement latest = announcements[^1];
        return new DiscoveredNetworkService(latest.Instance, ServiceType, latest.HostName, latest.Port, announcements.SelectMany(a => a.Addresses), latest.Txt);
    }

    /// <summary>
    ///     A service as announced on one network interface
    /// </summary>
    internal sealed record Announcement(string Instance, string HostName, int Port, IReadOnlyList<IPAddress> Addresses, string? InterfaceId, IReadOnlyList<string> Txt)
    {
        public static Announcement From(ServiceAnnouncement announcement)
        {
            return new Announcement(
                announcement.Instance,
                announcement.Hostname?.TrimEnd('.') ?? "",
                announcement.Port,
                announcement.Addresses?.ToList() ?? [],
                announcement.NetworkInterface?.Id,
                announcement.Txt?.ToList() ?? []
            );
        }
    }

    private static bool IsSame(DiscoveredNetworkService a, DiscoveredNetworkService b)
    {
        return a.HostName == b.HostName &&
               a.Port == b.Port &&
               a.Addresses.SequenceEqual(b.Addresses) &&
               a.Properties.Count == b.Properties.Count &&
               a.Properties.All(p => b.Properties.TryGetValue(p.Key, out string? value) && value == p.Value);
    }
}
