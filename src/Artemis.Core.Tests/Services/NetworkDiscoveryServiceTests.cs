using System.Net;
using Artemis.Core.Services;
using Artemis.Core.Tests.Infrastructure.Services;
using Serilog;

namespace Artemis.Core.Tests.Services;

/// <summary>
///     The network discovery service, without devices on the network: announcements are fed to the browser directly
/// </summary>
public class NetworkDiscoveryServiceTests : ServiceTestBase
{
    [Fact]
    public void TheService_IsRegisteredWithTheCoreServices()
    {
        Resolve<INetworkDiscoveryService>().ShouldBeOfType<NetworkDiscoveryService>();
    }

    [Theory]
    [InlineData("_wled._tcp", "_wled._tcp")]
    [InlineData("_wled._tcp.local", "_wled._tcp")]
    [InlineData("_wled._tcp.local.", "_wled._tcp")]
    [InlineData(" _NanoleafAPI._TCP ", "_nanoleafapi._tcp")]
    [InlineData("_hue._udp", "_hue._udp")]
    public void ServiceTypes_AreNormalized(string serviceType, string expected)
    {
        NetworkDiscoveryService.NormalizeServiceType(serviceType).ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("wled._tcp")]
    [InlineData("_wled")]
    [InlineData("_wled._http")]
    [InlineData("_-wled._tcp")]
    [InlineData("_sixteencharacter._tcp")]
    public void InvalidServiceTypes_AreRejected(string serviceType)
    {
        Should.Throw<ArgumentException>(() => NetworkDiscoveryService.NormalizeServiceType(serviceType));
    }

    [Fact]
    public void TxtRecords_BecomePropertiesIgnoringCase()
    {
        IReadOnlyDictionary<string, string?> properties = DiscoveredNetworkService.ParseTxtRecords(["mac=a1b2", "Flag", "=ignored", "Name=first", "name=second", "url=http://x/?a=b"]);

        properties.Count.ShouldBe(4);
        properties["MAC"].ShouldBe("a1b2");
        properties["flag"].ShouldBeNull();
        properties["name"].ShouldBe("first");
        properties["url"].ShouldBe("http://x/?a=b");
    }

    [Fact]
    public void Addresses_PutIPv4FirstAndLinkLocalLast()
    {
        IPAddress linkLocal = IPAddress.Parse("fe80::1");
        IPAddress global = IPAddress.Parse("2001:db8::1");
        IPAddress v4 = IPAddress.Parse("192.168.1.20");

        DiscoveredNetworkService.SortAddresses([linkLocal, global, v4, v4]).ShouldBe([v4, global, linkLocal]);
    }

    [Fact]
    public void ADeviceOnTwoInterfaces_IsOneServiceWithTheAddressesOfBoth()
    {
        using NetworkServiceBrowser browser = CreateBrowser();
        List<string> events = Record(browser);

        browser.OnAnnounced(Announce("WLED-Desk", "eth", "192.168.1.20"));
        browser.OnAnnounced(Announce("WLED-Desk", "wifi", "10.0.0.20"));

        DiscoveredNetworkService service = browser.Services.ShouldHaveSingleItem();
        service.InstanceName.ShouldBe("WLED-Desk");
        service.HostName.ShouldBe("wled-desk.local");
        service.Port.ShouldBe(80);
        service.Addresses.Select(a => a.ToString()).ShouldBe(["192.168.1.20", "10.0.0.20"], ignoreOrder: true);
        service.Properties["mac"].ShouldBe("a1b2");
        events.ShouldBe(["found WLED-Desk", "changed WLED-Desk"]);
    }

    [Fact]
    public void ADeviceIsLost_WhenItIsGoneFromEveryInterface()
    {
        using NetworkServiceBrowser browser = CreateBrowser();
        browser.OnAnnounced(Announce("WLED-Desk", "eth", "192.168.1.20"));
        browser.OnAnnounced(Announce("WLED-Desk", "wifi", "10.0.0.20"));
        List<string> events = Record(browser);

        browser.OnRemoved(Announce("WLED-Desk", "wifi", "10.0.0.20"));
        browser.Services.ShouldHaveSingleItem().Addresses.Select(a => a.ToString()).ShouldBe(["192.168.1.20"]);
        browser.OnRemoved(Announce("WLED-Desk", "eth", "192.168.1.20"));

        browser.Services.ShouldBeEmpty();
        events.ShouldBe(["changed WLED-Desk", "lost WLED-Desk"]);
    }

    [Fact]
    public void AnnouncingTheSameAgain_RaisesNothing()
    {
        using NetworkServiceBrowser browser = CreateBrowser();
        browser.OnAnnounced(Announce("WLED-Desk", "eth", "192.168.1.20"));
        List<string> events = Record(browser);

        browser.OnAnnounced(Announce("WLED-Desk", "eth", "192.168.1.20"));

        events.ShouldBeEmpty();
    }

    [Fact]
    public void ANewPort_ChangesTheService()
    {
        using NetworkServiceBrowser browser = CreateBrowser();
        browser.OnAnnounced(Announce("WLED-Desk", "eth", "192.168.1.20"));
        List<string> events = Record(browser);

        browser.OnAnnounced(Announce("WLED-Desk", "eth", "192.168.1.20", 8080));

        browser.Services.ShouldHaveSingleItem().Port.ShouldBe(8080);
        events.ShouldBe(["changed WLED-Desk"]);
    }

    [Fact]
    public void ADisposedBrowser_IgnoresAnnouncements()
    {
        NetworkServiceBrowser browser = CreateBrowser();
        List<string> events = Record(browser);

        browser.Dispose();
        browser.OnAnnounced(Announce("WLED-Desk", "eth", "192.168.1.20"));

        events.ShouldBeEmpty();
        browser.Services.ShouldBeEmpty();
    }

    [Fact]
    public async Task Discovering_ReturnsWithinTheDuration()
    {
        // Nothing on the network announces this type, the scan only has to start and stop cleanly
        NetworkDiscoveryService service = new(new LoggerConfiguration().CreateLogger());

        IReadOnlyList<DiscoveredNetworkService> services = await service.DiscoverAsync("_artemistest._tcp", TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);

        services.ShouldBeEmpty();
    }

    private static NetworkServiceBrowser CreateBrowser()
    {
        return new NetworkServiceBrowser("_wled._tcp", new LoggerConfiguration().CreateLogger(), false);
    }

    private static List<string> Record(INetworkServiceBrowser browser)
    {
        List<string> events = [];
        browser.ServiceFound += (_, e) => events.Add($"found {e.Service.InstanceName}");
        browser.ServiceChanged += (_, e) => events.Add($"changed {e.Service.InstanceName}");
        browser.ServiceLost += (_, e) => events.Add($"lost {e.Service.InstanceName}");
        return events;
    }

    private static NetworkServiceBrowser.Announcement Announce(string instance, string networkInterface, string address, int port = 80)
    {
        return new NetworkServiceBrowser.Announcement(instance, instance.ToLowerInvariant() + ".local", port, [IPAddress.Parse(address)], networkInterface, ["mac=a1b2"]);
    }
}
