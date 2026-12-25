using System.Net;
using Cosmos.Kernel.System.Network;
using TheSailOS.Core.Network;
using EndPoint = Cosmos.Kernel.System.Network.EndPoint;

namespace TheSailOS.Kernel.Hardware;

/// <summary>The first network card.</summary>
internal sealed class NetworkControl : INetworkControl
{
    /// <summary>Cosmos keeps one client per DHCP exchange and per pinged address, so these calls go one after another.</summary>
    private readonly Lock _lock = new();

    public NetworkStatus GetStatus()
    {
        if (NetworkManager.DeviceCount == 0)
        {
            return new NetworkStatus(null, null, IsLinkUp: false, null, null, null, []);
        }

        IPConfig? config = NetworkManager.Primary.IPConfig;
        return new NetworkStatus(
            NetworkManager.Name,
            NetworkManager.MacAddress?.ToString(),
            NetworkManager.LinkUp,
            Convert(config?.Address),
            Convert(config?.SubnetMask),
            Convert(config?.DefaultGateway),
            [.. DnsConfig.Nameservers.Select(server => Convert(server)!)]);
    }

    public bool RequestAddress()
    {
        lock (_lock)
        {
            using var client = new DhcpClient();
            return client.SendDiscoverPacket() != -1 && NetworkManager.Primary.IPConfig is not null;
        }
    }

    public bool Configure(IPAddress address, IPAddress mask, IPAddress gateway)
    {
        lock (_lock)
        {
            return IPConfig.Enable(Convert(address), Convert(mask), Convert(gateway));
        }
    }

    public void SetNameServers(IReadOnlyList<IPAddress> servers)
    {
        lock (_lock)
        {
            foreach (Address old in DnsConfig.Nameservers.ToArray())
            {
                DnsConfig.Remove(old);
            }

            foreach (IPAddress server in servers)
            {
                DnsConfig.Add(Convert(server));
            }
        }
    }

    public void Disable()
    {
        SetNameServers([]);
        lock (_lock)
        {
            NetworkStack.RemoveAllConfigIP();
        }
    }

    public TimeSpan? Ping(IPAddress address, TimeSpan timeout)
    {
        lock (_lock)
        {
            using var client = new IcmpClient();
            client.Connect(Convert(address));
            client.SendEcho();
            var sender = new EndPoint(Address4.Zero, 0);
            int elapsed = client.Receive(ref sender, (int)timeout.TotalMilliseconds);
            return elapsed < 0 ? null : TimeSpan.FromMilliseconds(elapsed);
        }
    }

    private static IPAddress? Convert(Address? address) => address is null ? null : IPAddress.Parse(address.ToString()!);

    private static Address4 Convert(IPAddress address)
    {
        byte[] bytes = [.. address.ToString().Split('.').Select(byte.Parse)];
        return new Address4(bytes[0], bytes[1], bytes[2], bytes[3]);
    }
}
