using System.Net;

namespace TheSailOS.Core.Network;

public sealed record NetworkSettings(
    NetworkMode Mode, IPAddress? Address = null, IPAddress? Mask = null, IPAddress? Gateway = null, IPAddress? NameServer = null);
