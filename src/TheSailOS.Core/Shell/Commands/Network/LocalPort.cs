using System.Net.Sockets;

namespace TheSailOS.Core.Shell.Commands.Network;

/// <summary>Chooses the own port of a UDP client. Cosmos does not choose one for port 0.</summary>
internal static class LocalPort
{
    private const int First = 49152;
    private const int Count = 16384;
    private const int MaximumAttempts = 50;

    /// <summary>Goes far from one port to the next: a system reserves ports in blocks. An odd number reaches all of them.</summary>
    private const uint Step = 7919;

    private static int s_next = Random.Shared.Next(Count);

    /// <summary>Opens a UDP socket on a free port.</summary>
    public static UdpClient Open()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return new UdpClient(Take());
            }
            catch (SocketException) when (attempt < MaximumAttempts)
            {
                // Somebody else has this port.
            }
        }
    }

    private static int Take() => First + (int)(unchecked((uint)Interlocked.Increment(ref s_next) * Step) % Count);
}
