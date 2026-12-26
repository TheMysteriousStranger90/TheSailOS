using System.Net;

namespace TheSailOS.Core.Network;

/// <param name="Mode">Where the address comes from.</param>
/// <param name="Address">The own address, if it is fixed.</param>
/// <param name="Mask">The subnet mask, if it is fixed.</param>
/// <param name="Gateway">The way to other networks, if it is fixed.</param>
/// <param name="NameServer">Who is asked for names, or <see langword="null"/> for the usual one.</param>
/// <param name="Card">The hardware address of the card to use, or <see langword="null"/> for the first one.</param>
public sealed record NetworkSettings(
    NetworkMode Mode, IPAddress? Address = null, IPAddress? Mask = null, IPAddress? Gateway = null, IPAddress? NameServer = null, string? Card = null);
