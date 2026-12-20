using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace Artemis.Core.Services;

/// <summary>
///     A service on the local network found through multicast DNS
/// </summary>
public sealed class DiscoveredNetworkService
{
    internal DiscoveredNetworkService(string instanceName, string serviceType, string hostName, int port, IEnumerable<IPAddress> addresses, IEnumerable<string> txtRecords)
    {
        InstanceName = instanceName;
        ServiceType = serviceType;
        HostName = hostName;
        Port = port;
        Addresses = SortAddresses(addresses);
        Properties = ParseTxtRecords(txtRecords);
    }

    /// <summary>
    ///     Gets the name the device announces itself with, unique among the services of its type on the network, for example
    ///     <c>WLED-Desk</c>
    /// </summary>
    public string InstanceName { get; }

    /// <summary>
    ///     Gets the DNS-SD service type, for example <c>_wled._tcp</c>
    /// </summary>
    public string ServiceType { get; }

    /// <summary>
    ///     Gets the host name of the device, for example <c>wled-desk.local</c>
    /// </summary>
    public string HostName { get; }

    /// <summary>
    ///     Gets the port of the service
    /// </summary>
    public int Port { get; }

    /// <summary>
    ///     Gets the addresses of the device, IPv4 addresses first and link-local IPv6 addresses last
    /// </summary>
    public IReadOnlyList<IPAddress> Addresses { get; }

    /// <summary>
    ///     Gets the address to connect to, the first of <see cref="Addresses" />, or <see langword="null" /> if the device
    ///     announced none
    /// </summary>
    public IPAddress? Address => Addresses.Count > 0 ? Addresses[0] : null;

    /// <summary>
    ///     Gets the properties from the TXT record of the service, with keys ignoring case. A key without a value has the value
    ///     <see langword="null" />
    /// </summary>
    public IReadOnlyDictionary<string, string?> Properties { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{InstanceName} ({ServiceType}) at {Address?.ToString() ?? HostName}:{Port}";
    }

    internal static IReadOnlyList<IPAddress> SortAddresses(IEnumerable<IPAddress> addresses)
    {
        return addresses.Distinct()
            .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : a.IsIPv6LinkLocal ? 2 : 1)
            .ToList();
    }

    // RFC 6763 section 6: "key=value" or "key" alone, keys ignore case and only the first occurrence of a key counts
    internal static IReadOnlyDictionary<string, string?> ParseTxtRecords(IEnumerable<string> txtRecords)
    {
        Dictionary<string, string?> properties = new(StringComparer.OrdinalIgnoreCase);
        foreach (string record in txtRecords)
        {
            int separator = record.IndexOf('=');
            string key = separator < 0 ? record : record[..separator];
            if (key.Length == 0)
                continue;

            properties.TryAdd(key, separator < 0 ? null : record[(separator + 1)..]);
        }

        return properties;
    }
}
