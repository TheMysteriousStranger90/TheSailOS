using System.Net;
using TheSailOS.Core.Network;

namespace TheSailOS.Core.Tests.Fakes;

internal sealed class FakeNetwork : INetworkControl
{
    private NetworkStatus _status = new("nic0", "52:54:00:12:34:56", IsLinkUp: true, null, null, null, []);

    public bool HasServer { get; set; } = true;

    public int Requests { get; private set; }

    /// <summary>The hardware address of the card in use.</summary>
    public string Card { get; private set; } = "52:54:00:12:34:56";

    public NetworkStatus GetStatus() => _status;

    public IReadOnlyList<NetworkCard> GetCards() =>
    [
        new("nic0", "52:54:00:12:34:56", IsLinkUp: true, Card.EndsWith("56", StringComparison.Ordinal), _status.Address, "fe80::5054:ff:fe12:3456"),
        new("nic1", "52:54:00:12:34:57", IsLinkUp: true, Card.EndsWith("57", StringComparison.Ordinal), null, null),
    ];

    public bool UseCard(string? hardwareAddress)
    {
        NetworkCard? card = GetCards().FirstOrDefault(card => hardwareAddress is null || card.HardwareAddress == hardwareAddress);
        Card = card?.HardwareAddress ?? Card;
        return card is not null;
    }

    public bool RequestAddress()
    {
        Requests++;
        if (HasServer)
        {
            Configure(IPAddress.Parse("10.0.2.15"), IPAddress.Parse("255.255.255.0"), IPAddress.Parse("10.0.2.2"));
        }

        return HasServer;
    }

    public bool Configure(IPAddress address, IPAddress mask, IPAddress gateway)
    {
        _status = _status with { Address = address, Mask = mask, Gateway = gateway };
        return true;
    }

    public void SetNameServers(IReadOnlyList<IPAddress> servers) => _status = _status with { NameServers = servers };

    public void Disable() => _status = _status with { Address = null, Mask = null, Gateway = null, NameServers = [] };

    public TimeSpan? Ping6(byte[] address, TimeSpan timeout) => address[^1] == 2 ? TimeSpan.FromMilliseconds(5) : null;

    public TimeSpan? Ping(IPAddress address, TimeSpan timeout) => address.ToString() == "10.0.2.2" ? TimeSpan.FromMilliseconds(20) : null;
}
