using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// A page that shows how the system is doing, for browsers on other machines: only encrypted, only after a login, and it
/// changes nothing.
/// </summary>
public sealed class StatusServer(SystemRuntime runtime) : RemoteServer(runtime, RemoteProtocol.Web, "remote.web-port")
{
    /// <summary>Browsers accept a cookie with this name only over an encrypted connection.</summary>
    private const string CookieName = "__Host-session";
    private const int TimeoutMilliseconds = 15_000;
    private const int MaximumSessions = 20;

    /// <summary>Nothing comes from anywhere else, no script stands in the page, and nobody puts the page into another one.</summary>
    private const string Policy = "default-src 'none'; style-src 'self'; script-src 'self'; img-src 'self'; connect-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Session> _sessions = [];
    private readonly StatusReport _report = new(runtime);

    public override string Name => "web";

    public override string Description => "Shows the state of the system in a browser";

    protected override void Prepare() => Runtime.Certificate.Get();

    protected override void Serve(SailProcess process, Socket socket, IPAddress address)
    {
        using Stream stream = SecureServerStream.Accept(socket, Runtime.Certificate.Get(), TimeoutMilliseconds);
        while (!process.IsCancelled)
        {
            HttpRequest? request;
            try
            {
                request = HttpRequest.Read(stream);
            }
            catch (InvalidDataException)
            {
                Write(stream, new Answer(400, "text/plain", "Bad request"), isLast: true);
                return;
            }

            if (request is null)
            {
                return;
            }

            bool isLast = !request.WantsToStay;
            Write(stream, CreateAnswer(request, address), isLast);
            if (isLast)
            {
                return;
            }
        }
    }

    private Answer CreateAnswer(HttpRequest request, IPAddress address)
    {
        StatusTexts texts = StatusTexts.For(request["Accept-Language"]);
        UserAccount? account = FindUser(request, address);
        return (request.Method, request.Path) switch
        {
            ("GET", "/style.css") => new Answer(200, "text/css", StatusPage.Style),
            ("GET", "/status.js") => new Answer(200, "text/javascript", StatusPage.Script),
            ("GET", "/sail.svg") => new Answer(200, "image/svg+xml", StatusPage.Picture),
            ("GET", "/") when account is null => new Answer(200, "text/html", StatusPage.CreateLogin(texts, isRefused: false)),
            ("GET", "/") => new Answer(200, "text/html", StatusPage.Create(texts, _report.Create(account.Identity, texts))),
            ("GET", "/status") when account is null => new Answer(401, "text/plain", "Log in"),
            ("GET", "/status") => new Answer(200, "text/html", StatusPage.CreateState(texts, _report.Create(account.Identity, texts))),
            ("POST", "/login") => LogIn(request, address, texts),
            ("POST", "/logout") => LogOut(request),
            _ => new Answer(404, "text/plain", "Not found"),
        };
    }

    private Answer LogIn(HttpRequest request, IPAddress address, StatusTexts texts)
    {
        // Another page must not log somebody in without their knowledge.
        if (request["Origin"] is { Length: > 0 } origin && !origin.Equals("https://" + request["Host"], StringComparison.OrdinalIgnoreCase))
        {
            return new Answer(403, "text/plain", "Forbidden");
        }

        if (Access.SignIn(RemoteProtocol.Web, address, request.GetField("name"), request.GetField("password")) is not { } account)
        {
            return new Answer(403, "text/html", StatusPage.CreateLogin(texts, isRefused: true));
        }

        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        RemoteConnection connection = Access.Add(RemoteProtocol.Web, address, account.Name, () => Forget(token));
        Session? oldest = null;
        lock (_lock)
        {
            if (_sessions.Count >= MaximumSessions)
            {
                string first = _sessions.MinBy(static pair => pair.Value.LastUse).Key;
                _sessions.Remove(first, out oldest);
            }

            _sessions[token] = new Session(account.Name, address.ToString(), connection) { LastUse = Environment.TickCount64 };
        }

        if (oldest is not null)
        {
            Access.Remove(oldest.Connection);
        }

        return new Answer(303, "text/plain", "") { Location = "/", Cookie = $"{CookieName}={token}; Path=/; Secure; HttpOnly; SameSite=Strict" };
    }

    private Answer LogOut(HttpRequest request)
    {
        if (request.GetCookie(CookieName) is { } token)
        {
            Forget(token);
        }

        return new Answer(303, "text/plain", "") { Location = "/", Cookie = $"{CookieName}=; Path=/; Secure; HttpOnly; SameSite=Strict; Max-Age=0" };
    }

    private void Forget(string token)
    {
        Session? session;
        lock (_lock)
        {
            _sessions.Remove(token, out session);
        }

        if (session is not null)
        {
            Access.Remove(session.Connection);
        }
    }

    /// <summary>Who has sent a request. A session ends when it was not used for a while, and it does not move to another machine.</summary>
    private UserAccount? FindUser(HttpRequest request, IPAddress address)
    {
        ForgetOld();
        if (request.GetCookie(CookieName) is not { } token)
        {
            return null;
        }

        Session? session;
        lock (_lock)
        {
            if (!_sessions.TryGetValue(token, out session) || session.Address != address.ToString())
            {
                return null;
            }

            // The page asks by itself every few seconds. That is no sign of life.
            if (request.Path != "/status")
            {
                session.LastUse = Environment.TickCount64;
            }
        }

        if (Runtime.System.Users.Find(session.UserName) is { IsDisabled: false } account)
        {
            return account;
        }

        Forget(token);
        return null;
    }

    private void ForgetOld()
    {
        long limit = Environment.TickCount64 - (long)Access.IdleTime.TotalMilliseconds;
        string[] old;
        lock (_lock)
        {
            old = [.. _sessions.Where(pair => pair.Value.LastUse < limit).Select(static pair => pair.Key)];
        }

        foreach (string token in old)
        {
            Forget(token);
        }
    }

    private static void Write(Stream stream, Answer answer, bool isLast)
    {
        byte[] body = Encoding.UTF8.GetBytes(answer.Body);
        var head = new StringBuilder();
        head.Append(CultureInfo.InvariantCulture, $"HTTP/1.1 {answer.Status} {(answer.Status < 400 ? "OK" : "No")}\r\n");
        head.Append(CultureInfo.InvariantCulture, $"Content-Type: {answer.Type}; charset=utf-8\r\nContent-Length: {body.Length}\r\n");
        head.Append(CultureInfo.InvariantCulture, $"Content-Security-Policy: {Policy}\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: same-origin\r\nCache-Control: no-store\r\n");
        head.Append(isLast ? "Connection: close\r\n" : "Connection: keep-alive\r\n");
        if (answer.Location is { } location)
        {
            head.Append(CultureInfo.InvariantCulture, $"Location: {location}\r\n");
        }

        if (answer.Cookie is { } cookie)
        {
            head.Append(CultureInfo.InvariantCulture, $"Set-Cookie: {cookie}\r\n");
        }

        byte[] all = [.. Encoding.ASCII.GetBytes(head.Append("\r\n").ToString()), .. body];
        stream.Write(all, 0, all.Length);
        stream.Flush();
    }

    private sealed record Answer(int Status, string Type, string Body)
    {
        public string? Location { get; init; }

        public string? Cookie { get; init; }
    }

    private sealed record Session(string UserName, string Address, RemoteConnection Connection)
    {
        public long LastUse { get; set; }
    }
}
