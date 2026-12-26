using System.Net;
using System.Net.Sockets;

namespace TheSailOS.Core.Network.Remote;

/// <summary>The ports for the contents of files. There are few, so that a firewall can let them through.</summary>
internal static class FtpDataPorts
{
    public const int First = 50000;
    public const int Last = 50009;

    private static int s_next;

    /// <exception cref="IOException">All of them are in use.</exception>
    public static (TcpListener Listener, int Port) Open()
    {
        const int Count = Last - First + 1;
        for (int i = 0; i < Count; i++)
        {
            // The next one each time: the one before may still be closing.
            int port = First + (int)((uint)Interlocked.Increment(ref s_next) % Count);
            var listener = new TcpListener(IPAddress.Any, port);
            try
            {
                listener.Start();
                return (listener, port);
            }
            catch (SocketException)
            {
                // Another transfer has it.
                listener.Stop();
            }
        }

        throw new IOException("All ports for files are in use.");
    }
}
