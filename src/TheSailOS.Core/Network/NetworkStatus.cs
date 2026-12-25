using System.Net;

namespace TheSailOS.Core.Network;

/// <param name="Device">The name of the network card, or <see langword="null"/> if there is none.</param>
/// <param name="HardwareAddress">Its MAC address.</param>
/// <param name="IsLinkUp">Whether a cable is connected.</param>
/// <param name="Address">The own address, or <see langword="null"/> while the network is off.</param>
/// <param name="Mask">The subnet mask.</param>
/// <param name="Gateway">The way to other networks.</param>
/// <param name="NameServers">Who is asked for names.</param>
public sealed record NetworkStatus(
    string? Device, string? HardwareAddress, bool IsLinkUp, IPAddress? Address, IPAddress? Mask, IPAddress? Gateway, IReadOnlyList<IPAddress> NameServers);
