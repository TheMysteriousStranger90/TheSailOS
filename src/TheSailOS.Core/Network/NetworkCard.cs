using System.Net;

namespace TheSailOS.Core.Network;

/// <param name="Name">The name of its driver.</param>
/// <param name="HardwareAddress">Its MAC address, which tells it from the others.</param>
/// <param name="IsLinkUp">Whether a cable is connected.</param>
/// <param name="IsUsed">Whether the system talks through it.</param>
/// <param name="Address">Its address, or <see langword="null"/>.</param>
/// <param name="LocalAddress6">Its IPv6 address in the local network, or <see langword="null"/>.</param>
public sealed record NetworkCard(string Name, string HardwareAddress, bool IsLinkUp, bool IsUsed, IPAddress? Address, string? LocalAddress6);
