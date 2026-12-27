using System.Net;
using System.Net.Sockets;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>
/// Shows the desktop of this machine in a browser on another one, and passes on what is done there. It is the same
/// desktop that can be seen at the machine, not a second one.
/// </summary>
public sealed class DesktopServer(SystemRuntime runtime) : WebServer(runtime, RemoteProtocol.Desktop, "remote.desktop-port", "desktop")
{
    /// <summary>1 lets nobody touch anything from outside.</summary>
    public const string ViewOnlySetting = "remote.desktop-view-only";

    /// <summary>So many frames may be on their way. With one only, each would wait for the answer to the one before.</summary>
    private const int MaximumOnTheWay = 2;

    /// <summary>How long to wait for something from the browser before looking at the desktop again.</summary>
    private const int ShortWaitMicroseconds = 4_000;

    /// <summary>For so long the browser may not answer at all.</summary>
    private const int SilenceMilliseconds = 30_000;

    /// <summary>Its buffers are large, so the next browser gets them too.</summary>
    private ScreenSender? _spare;

    public override string Name => "desktop";

    public override string Description => "Shows the desktop in a browser";

    private protected override WebServerAnswer? CreateAnswer(HttpRequest request, UserAccount? account, StatusTexts texts) => (request.Method, request.Path) switch
    {
        ("GET", "/desktop.css") => new WebServerAnswer(200, "text/css", DesktopPage.Style),
        ("GET", "/desktop.js") => new WebServerAnswer(200, "text/javascript", DesktopPage.Script),
        ("GET", "/alive") => new WebServerAnswer(account is null ? 401 : 200, "text/plain", ""),
        ("GET", "/") when account is not null => new WebServerAnswer(200, "text/html", DesktopPage.Create(texts, account.Name)),
        _ => null,
    };

    private protected override void ServeUpgrade(SailProcess process, Socket socket, SecureServerStream stream, HttpRequest request, IPAddress address)
    {
        // A page of somebody else could open a WebSocket too, and the browser would add the cookie.
        if (request.Path != "/screen" || !IsFromHere(request) || FindSession(request, address) is not { } session)
        {
            Refuse(stream, 403);
            return;
        }

        if (WebSocketChannel.Accept(stream, request) is not { } channel)
        {
            Refuse(stream, 400);
            return;
        }

        (ScreenViewer? viewer, ScreenEnd problem) = Runtime.Screen.Connect(session.Account.Name);
        if (viewer is null)
        {
            ScreenSender.SendGoodbye(channel, problem);
            return;
        }

        RemoteConnection connection = Access.Add(RemoteProtocol.Desktop, address, session.Account.Name, () =>
        {
            // The page must not come back without the password.
            Forget(session.Token);
            viewer.End(ScreenEnd.Disconnected);
        });
        ScreenSender? sender = Interlocked.Exchange(ref _spare, null);
        if (sender is null || sender.Width != Runtime.Screen.Width || sender.Height != Runtime.Screen.Height)
        {
            sender = new ScreenSender(Runtime.Screen.Width, Runtime.Screen.Height);
        }

        try
        {
            Show(process, socket, stream, channel, viewer, sender, session.Token);
        }
        finally
        {
            viewer.End(ScreenEnd.Disconnected);
            Access.Remove(connection);
            _spare = sender;
        }
    }

    private void Show(SailProcess process, Socket socket, SecureServerStream stream, WebSocketChannel channel, ScreenViewer viewer, ScreenSender sender, string token)
    {
        RemoteScreen screen = Runtime.Screen;
        sender.SendHello(channel, IsViewOnly);
        int onTheWay = 0;
        long lastInput = Environment.TickCount64, lastAnswer = lastInput;
        while (viewer.EndReason == ScreenEnd.None && !process.IsCancelled)
        {
            while (stream.HasInput || socket.Poll(ShortWaitMicroseconds, SelectMode.SelectRead))
            {
                if (channel.Read() is not { } message)
                {
                    return;
                }

                lastAnswer = Environment.TickCount64;
                if (ScreenInputReader.IsDrawn(message.Span))
                {
                    onTheWay = Math.Max(0, onTheWay - 1);
                    break;
                }

                if (ScreenInputReader.Read(message.Span) is { } input)
                {
                    lastInput = lastAnswer;
                    Touch(token);
                    if (!IsViewOnly)
                    {
                        screen.AddInput(viewer, input);
                    }
                }
            }

            long now = Environment.TickCount64;
            if (now - lastInput > Access.IdleTime.TotalMilliseconds)
            {
                viewer.End(ScreenEnd.Idle);
                Forget(token);
            }

            if (viewer.EndReason != ScreenEnd.None)
            {
                break;
            }

            if ((sender.Width, sender.Height) != (screen.Width, screen.Height))
            {
                // The page takes a second greeting for a new size.
                sender = new ScreenSender(screen.Width, screen.Height);
                sender.SendHello(channel, IsViewOnly);
                onTheWay = 0;
            }

            ScreenSender.SendNews(channel, screen, viewer);
            if (onTheWay < MaximumOnTheWay)
            {
                if (sender.SendChanges(channel, screen, viewer))
                {
                    lastAnswer = onTheWay == 0 ? now : lastAnswer;
                    onTheWay++;
                }
            }
            else if (now - lastAnswer > SilenceMilliseconds)
            {
                return;
            }
        }

        ScreenSender.SendGoodbye(channel, viewer.EndReason == ScreenEnd.None ? ScreenEnd.Disconnected : viewer.EndReason);
    }

    private bool IsViewOnly => Runtime.System.Settings[ViewOnlySetting] == 1;
}
