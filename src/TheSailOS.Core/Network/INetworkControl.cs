using System.Net;

namespace TheSailOS.Core.Network;

/// <summary>The network card and the part of the network that has no class in .NET.</summary>
public interface INetworkControl
{
    NetworkStatus GetStatus();

    /// <summary>Asks the DHCP server for an address. Takes several seconds if there is none.</summary>
    bool RequestAddress();

    /// <returns>False if there is no network card.</returns>
    bool Configure(IPAddress address, IPAddress mask, IPAddress gateway);

    void SetNameServers(IReadOnlyList<IPAddress> servers);

    void Disable();

    /// <returns>How long the answer took, or <see langword="null"/> if none came.</returns>
    TimeSpan? Ping(IPAddress address, TimeSpan timeout);
}
