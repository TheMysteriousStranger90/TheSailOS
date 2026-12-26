using System.Net;
using System.Net.Sockets;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Services;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// A server for other machines: waits for connections and gives each one a process of its own. It is off until an
/// administrator switches it on.
/// </summary>
/// <param name="runtime">The running system.</param>
/// <param name="protocol">What it speaks.</param>
/// <param name="portSetting">The setting with its port.</param>
public abstract class RemoteServer(SystemRuntime runtime, RemoteProtocol protocol, string portSetting) : SystemService
{
    private const int WriteTimeoutMilliseconds = 15_000;
    private static readonly TimeSpan s_waitForClient = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan s_retry = TimeSpan.FromSeconds(5);

    private readonly Lock _lock = new();
    private readonly HashSet<SailProcess> _clients = [];

    public override bool StartsByDefault => false;

    public RemoteProtocol Protocol => protocol;

    public string PortSetting => portSetting;

    /// <summary>The port it listens on, or 0 while it does not.</summary>
    public int Port { get; private set; }

    protected SystemRuntime Runtime => runtime;

    protected RemoteAccess Access => runtime.Remote;

    public override void Run(SailProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);

        try
        {
            while (!process.IsCancelled)
            {
                int port = runtime.System.Settings[portSetting];
                try
                {
                    Listen(process, port);
                }
                catch (SocketException)
                {
                    runtime.System.Log.Write(EventLevel.Error, Identity.SystemName, $"{protocol} cannot listen on port {port}");
                    process.Sleep(s_retry);
                }
            }
        }
        finally
        {
            Port = 0;
            CloseClients();
        }
    }

    /// <summary>Talks to a client until one of both has enough. Runs in a process of its own.</summary>
    /// <param name="process">Its process. It should end soon when that is cancelled.</param>
    /// <param name="socket">The connection.</param>
    /// <param name="address">Who it is.</param>
    protected abstract void Serve(SailProcess process, Socket socket, IPAddress address);

    /// <summary>Called before the first client is let in.</summary>
    protected virtual void Prepare()
    {
    }

    private void Listen(SailProcess process, int port)
    {
        Prepare();
        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        try
        {
            Port = port;
            runtime.System.Log.Write(EventLevel.Info, Identity.SystemName, $"{protocol} listens on port {port}");

            // Another port in the settings takes effect at once.
            while (runtime.System.Settings[portSetting] == port)
            {
                if (listener.Pending())
                {
                    Accept(listener.AcceptSocket());
                }
                else if (!process.Sleep(s_waitForClient))
                {
                    return;
                }
            }
        }
        finally
        {
            Port = 0;
            listener.Stop();
        }
    }

    private void Accept(Socket socket)
    {
        if (socket.RemoteEndPoint is not IPEndPoint { Address: { } address } || !Access.TryEnter(address))
        {
            socket.Close();
            return;
        }

        try
        {
            runtime.Processes.Start(Name, Identity.SystemName, ProcessKind.Service, client => Handle(client, socket, address));
        }
        catch (InvalidOperationException)
        {
            // There is no memory for another one.
            socket.Close();
            Access.Leave(address);
        }
    }

    private void Handle(SailProcess client, Socket socket, IPAddress address)
    {
        lock (_lock)
        {
            _clients.Add(client);
        }

        try
        {
            socket.SendTimeout = WriteTimeoutMilliseconds;
            Serve(client, socket, address);
        }
#pragma warning disable CA1031 // Whatever a stranger does must not end more than its own connection, and the sockets of Cosmos throw anything.
        catch (Exception exception) when (exception is not OutOfMemoryException)
#pragma warning restore CA1031
        {
            // The other side has gone or talks nonsense.
        }
        finally
        {
            lock (_lock)
            {
                _clients.Remove(client);
            }

            Close(socket);
            Access.Leave(address);
        }
    }

    private static void Close(Socket socket)
    {
        try
        {
            socket.Close();
        }
        catch (Exception exception) when (exception is SocketException or InvalidOperationException or IOException)
        {
            // It is closed already.
        }
    }

    private void CloseClients()
    {
        lock (_lock)
        {
            foreach (SailProcess client in _clients)
            {
                client.Cancel();
            }
        }
    }
}
