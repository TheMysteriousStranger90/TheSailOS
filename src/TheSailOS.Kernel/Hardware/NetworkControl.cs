using System.Net;
using Cosmos.Kernel.System.Network;
using TheSailOS.Core.Network;
using EndPoint = Cosmos.Kernel.System.Network.EndPoint;

namespace TheSailOS.Kernel.Hardware;

/// <summary>The network cards. The first one is used unless another was chosen.</summary>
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

    public IReadOnlyList<NetworkCard> GetCards() =>
    [
        .. Enumerable.Range(0, NetworkManager.DeviceCount).Select(NetworkManager.GetAdapter).Where(static card => card.IsValid).Select(static card => new NetworkCard(
            card.Name ?? "?",
            card.MacAddress?.ToString() ?? "",
            card.LinkUp,
            card == NetworkManager.Primary,
            Convert(card.IPConfig?.Address),
            card.LinkLocalAddress?.ToString())),
    ];

    public bool UseCard(string? hardwareAddress)
    {
        lock (_lock)
        {
            for (int i = 0; i < NetworkManager.DeviceCount; i++)
            {
                NetworkAdapter card = NetworkManager.GetAdapter(i);
                if (card.IsValid && (hardwareAddress is null || string.Equals(card.MacAddress?.ToString(), hardwareAddress, StringComparison.OrdinalIgnoreCase)))
                {
                    NetworkManager.Primary = card;
                    return true;
                }
            }

            return false;
        }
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

    public TimeSpan? Ping6(byte[] address, TimeSpan timeout)
    {
        lock (_lock)
        {
            // The answer to an echo tells nothing about the address if the network is off.
            if (NetworkManager.Primary.LinkLocalAddress is null)
            {
                return null;
            }

            using var client = new Icmpv6Client();
            client.Connect(new Address6(address));
            client.SendEcho();
            var sender = new EndPoint(Address6.Zero, 0);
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
