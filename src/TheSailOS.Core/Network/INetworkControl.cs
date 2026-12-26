using System.Net;

namespace TheSailOS.Core.Network;

/// <summary>The network card and the part of the network that has no class in .NET.</summary>
public interface INetworkControl
{
    /// <summary>The card in use.</summary>
    NetworkStatus GetStatus();

    IReadOnlyList<NetworkCard> GetCards();

    /// <summary>Talks through another card from now on. The addresses have to be set again.</summary>
    /// <param name="hardwareAddress">Its MAC address, or <see langword="null"/> for the first one.</param>
    /// <returns>False if there is no such card.</returns>
    bool UseCard(string? hardwareAddress);

    /// <summary>Asks the DHCP server for an address. Takes several seconds if there is none.</summary>
    bool RequestAddress();

    /// <returns>False if there is no network card.</returns>
    bool Configure(IPAddress address, IPAddress mask, IPAddress gateway);

    void SetNameServers(IReadOnlyList<IPAddress> servers);

    void Disable();

    /// <returns>How long the answer took, or <see langword="null"/> if none came.</returns>
    TimeSpan? Ping(IPAddress address, TimeSpan timeout);

    /// <summary>The same for an IPv6 address in the local network.</summary>
    /// <param name="address">Its 16 bytes.</param>
    /// <param name="timeout">How long to wait.</param>
    TimeSpan? Ping6(byte[] address, TimeSpan timeout);
}
