using System.Net;
using System.Net.Sockets;
using System.Text;
using TheSailOS.Core.Consoles;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// A shell for other machines. Telnet encrypts nothing, not even the password, so it is only for networks where one
/// trusts everybody.
/// </summary>
public sealed class TelnetServer(SystemRuntime runtime) : RemoteServer(runtime, RemoteProtocol.Telnet, "remote.telnet-port")
{
    private const int MaximumWidth = 250;
    private const int MaximumHeight = 100;
    private const int MaximumTries = 3;
    private const int PauseMilliseconds = 20;

    /// <summary>After an Escape the rest of a key follows at once.</summary>
    private const long EscapeMilliseconds = 100;
    private static readonly TimeSpan s_loginTime = TimeSpan.FromMinutes(1);

    /// <summary>The server shows what is typed, line ends are no signals, and the client tells the size of its window.</summary>
    private static readonly byte[] s_greeting = [255, 251, 1, 255, 251, 3, 255, 253, 3, 255, 253, 31];

    public override string Name => "telnet";

    public override string Description => "Lets users in with Telnet, without encryption";

    protected override void Serve(SailProcess process, Socket socket, IPAddress address)
    {
        using var stream = new NetworkStream(socket, ownsSocket: false);
        stream.Write(s_greeting);
        var screen = new TerminalScreen(80, 24);
        var state = new State();

        // The login waits for keys while this thread passes them on, so it needs one of its own.
        Runtime.Processes.Start("telnet-login", Identity.SystemName, ProcessKind.Service, _ => LogIn(screen, address, state), screen.Close);
        try
        {
            Pump(process, socket, stream, screen, state);
        }
        finally
        {
            state.Terminal?.Close();
            screen.Close();
            if (state.Connection is { } connection)
            {
                Access.Remove(connection);
            }
        }
    }

    /// <summary>Carries keys to the screen and what has changed on it back.</summary>
    private void Pump(SailProcess process, Socket socket, NetworkStream stream, TerminalScreen screen, State state)
    {
        byte[] buffer = new byte[1024];
        var painter = new TelnetPainter(screen);
        var decoder = new TelnetDecoder(screen.Press, (width, height) =>
            screen.Resize(Math.Min(width, MaximumWidth), Math.Min(height, MaximumHeight)));
        int changes = 0;
        int painted = -1;
        screen.Changed += () => Interlocked.Increment(ref changes);
        long started = Environment.TickCount64;
        long lastKey = started;
        while (!process.IsCancelled && !state.IsClosing)
        {
            bool isBusy = false;
            if (socket.Available > 0)
            {
                int count = stream.Read(buffer, 0, buffer.Length);
                decoder.Decode(buffer.AsSpan(0, count));
                lastKey = Environment.TickCount64;
                isBusy = true;
            }
            else if (IsClosed(socket))
            {
                return;
            }
            else if (Environment.TickCount64 - lastKey > EscapeMilliseconds)
            {
                decoder.Flush();
            }

            int current = Volatile.Read(ref changes);
            bool isOver = state.IsOver;
            if (current != painted || isOver)
            {
                painted = current;
                Send(stream, painter.Paint());
                isBusy = true;
            }

            long now = Environment.TickCount64;
            if (isOver || (state.Connection is null && now - started > s_loginTime.TotalMilliseconds) || now - lastKey > Access.IdleTime.TotalMilliseconds)
            {
                Send(stream, "\u001b[0m\r\n");
                return;
            }

            if (!isBusy)
            {
                Thread.Sleep(PauseMilliseconds);
            }
        }
    }

    private static void Send(NetworkStream stream, string text)
    {
        if (text.Length > 0)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }
    }

    /// <summary>Whether the other side has said goodbye and everything it has sent was read.</summary>
    private static bool IsClosed(Socket socket)
    {
        bool isConnected = socket.Connected;
        return socket.Poll(0, SelectMode.SelectRead) ? socket.Available == 0 : !isConnected;
    }

    private void LogIn(TerminalScreen screen, IPAddress address, State state)
    {
        try
        {
            var prompt = new ScreenPrompt(screen, keyboard: null);
            screen.Write($"{ProductInfo.Name} {ProductInfo.Version}\n\n", ConsoleColor.Magenta);
            for (int i = 0; i < MaximumTries; i++)
            {
                string name = prompt.ReadLine("User: ").Trim();
                string password = prompt.ReadSecret("Password: ");
                if (Access.SignIn(RemoteProtocol.Telnet, address, name, password) is { } account)
                {
                    StartShell(screen, address, state, account);
                    return;
                }

                screen.Write("This was refused.\n", ConsoleColor.Red);
            }

            state.IsOver = true;
        }
        catch (Exception exception) when (exception is OperationCanceledException or InvalidOperationException)
        {
            // The client has gone, or there is no memory for a shell.
            state.IsOver = true;
        }
    }

    private void StartShell(TerminalScreen screen, IPAddress address, State state, UserAccount account)
    {
        screen.Clear();
        var terminal = new TerminalSession(Runtime, account.Name, screen, static _ => { }, isRemote: true);
        terminal.Ended += () => state.IsOver = true;
        state.Connection = Access.Add(RemoteProtocol.Telnet, address, account.Name, () => state.IsClosing = true);
        state.Terminal = terminal;
        terminal.Start();
        Runtime.System.Log.Write(EventLevel.Info, account.Name, "Session started");
    }

    /// <summary>What the two threads of a connection know about each other.</summary>
    private sealed class State
    {
        private volatile bool _isOver;
        private volatile bool _isClosing;
        private volatile TerminalSession? _terminal;
        private volatile RemoteConnection? _connection;

        /// <summary>The shell has ended. What it has written last still has to be sent.</summary>
        public bool IsOver
        {
            get => _isOver;
            set => _isOver = value;
        }

        /// <summary>Somebody has ended the connection.</summary>
        public bool IsClosing
        {
            get => _isClosing;
            set => _isClosing = value;
        }

        public TerminalSession? Terminal
        {
            get => _terminal;
            set => _terminal = value;
        }

        public RemoteConnection? Connection
        {
            get => _connection;
            set => _connection = value;
        }
    }
}
