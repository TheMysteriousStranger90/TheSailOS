using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Network.Remote;

/// <summary>A server for browsers on other machines: only encrypted, and only after a login.</summary>
/// <param name="runtime">The running system.</param>
/// <param name="protocol">What it shows.</param>
/// <param name="portSetting">The setting with its port.</param>
/// <param name="cookie">
/// The name of its cookie. Browsers give cookies to all ports of a machine, so each server needs another one.
/// </param>
public abstract class WebServer(SystemRuntime runtime, RemoteProtocol protocol, string portSetting, string cookie) : RemoteServer(runtime, protocol, portSetting)
{
    private const int TimeoutMilliseconds = 15_000;
    private const int MaximumSessions = 20;

    /// <summary>Nothing comes from anywhere else, no script stands in the page, and nobody puts the page into another one.</summary>
    private const string Policy = "default-src 'none'; style-src 'self'; script-src 'self'; img-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'; connect-src 'self'";

    /// <summary>Browsers accept a cookie with this beginning only over an encrypted connection.</summary>
    private readonly string _cookieName = "__Host-" + cookie;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Session> _sessions = [];

    protected override void Prepare() => Runtime.Certificate.Get();

    protected override void Serve(SailProcess process, Socket socket, IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(process);

        using SecureServerStream stream = SecureServerStream.Accept(socket, Runtime.Certificate.Get(), TimeoutMilliseconds);
        while (!process.IsCancelled)
        {
            HttpRequest? request;
            try
            {
                request = HttpRequest.Read(stream);
            }
            catch (InvalidDataException)
            {
                Write(stream, new WebServerAnswer(400, "text/plain", "Bad request"), "", isLast: true);
                return;
            }

            if (request is null)
            {
                return;
            }

            if (request["Upgrade"].Length > 0)
            {
                ServeUpgrade(process, socket, stream, request, address);
                return;
            }

            bool isLast = !request.WantsToStay;
            Write(stream, CreateAnswer(request, address), GetHost(request), isLast);
            if (isLast)
            {
                return;
            }
        }
    }

    /// <summary>Answers a request that has nothing to do with the login.</summary>
    /// <param name="request">What the browser wants.</param>
    /// <param name="account">Who it is, or <see langword="null"/> before the login.</param>
    /// <param name="texts">The language of the browser.</param>
    private protected abstract WebServerAnswer? CreateAnswer(HttpRequest request, UserAccount? account, StatusTexts texts);

    /// <summary>The browser wants to speak something else than HTTP from now on.</summary>
    private protected virtual void ServeUpgrade(SailProcess process, Socket socket, SecureServerStream stream, HttpRequest request, IPAddress address) =>
        Write(stream, new WebServerAnswer(400, "text/plain", "Bad request"), "", isLast: true);

    /// <summary>Shows a login among the connections, if the server does not do that at another time.</summary>
    private protected virtual RemoteConnection? Connect(UserAccount account, IPAddress address, string token) => null;

    private protected static void Refuse(SecureServerStream stream, int status) => Write(stream, new WebServerAnswer(status, "text/plain", "No"), "", isLast: true);

    /// <summary>Who has sent a request, and the secret that says so.</summary>
    private protected (UserAccount Account, string Token)? FindSession(HttpRequest request, IPAddress address) =>
        FindUser(request, address) is { } account && request.GetCookie(_cookieName) is { } token ? (account, token) : null;

    /// <summary>Whether a request comes from a page of this server. Any other page could send one too, together with the cookie.</summary>
    private protected static bool IsFromHere(HttpRequest request) =>
        request["Origin"].Equals("https://" + request["Host"], StringComparison.OrdinalIgnoreCase);

    /// <summary>The user is still doing something.</summary>
    private protected void Touch(string token)
    {
        lock (_lock)
        {
            if (_sessions.TryGetValue(token, out Session? session))
            {
                session.LastUse = Environment.TickCount64;
            }
        }
    }

    private WebServerAnswer CreateAnswer(HttpRequest request, IPAddress address)
    {
        StatusTexts texts = StatusTexts.For(request["Accept-Language"]);
        UserAccount? account = FindUser(request, address);
        return (request.Method, request.Path) switch
        {
            ("GET", "/style.css") => new WebServerAnswer(200, "text/css", StatusPage.Style),
            ("GET", "/sail.svg") => new WebServerAnswer(200, "image/svg+xml", StatusPage.Picture),
            ("GET", "/") when account is null => new WebServerAnswer(200, "text/html", StatusPage.CreateLogin(texts, isRefused: false)),
            ("POST", "/login") => LogIn(request, address, texts),
            ("POST", "/logout") => LogOut(request),
            _ => CreateAnswer(request, account, texts) ?? new WebServerAnswer(404, "text/plain", "Not found"),
        };
    }

    private WebServerAnswer LogIn(HttpRequest request, IPAddress address, StatusTexts texts)
    {
        // Another page must not log somebody in without their knowledge.
        if (request["Origin"].Length > 0 && !IsFromHere(request))
        {
            return new WebServerAnswer(403, "text/plain", "Forbidden");
        }

        if (Access.SignIn(Protocol, address, request.GetField("name"), request.GetField("password")) is not { } account)
        {
            return new WebServerAnswer(403, "text/html", StatusPage.CreateLogin(texts, isRefused: true));
        }

        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        RemoteConnection? connection = Connect(account, address, token);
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

        if (oldest?.Connection is { } old)
        {
            Access.Remove(old);
        }

        return new WebServerAnswer(303, "text/plain", "") { Location = "/", Cookie = $"{_cookieName}={token}; Path=/; Secure; HttpOnly; SameSite=Strict" };
    }

    private WebServerAnswer LogOut(HttpRequest request)
    {
        if (request.GetCookie(_cookieName) is { } token)
        {
            Forget(token);
        }

        return new WebServerAnswer(303, "text/plain", "") { Location = "/", Cookie = $"{_cookieName}=; Path=/; Secure; HttpOnly; SameSite=Strict; Max-Age=0" };
    }

    private protected void Forget(string token)
    {
        Session? session;
        lock (_lock)
        {
            _sessions.Remove(token, out session);
        }

        if (session?.Connection is { } connection)
        {
            Access.Remove(connection);
        }
    }

    /// <summary>Who has sent a request. A session ends when it was not used for a while, and it does not move to another machine.</summary>
    private UserAccount? FindUser(HttpRequest request, IPAddress address)
    {
        ForgetOld();
        if (request.GetCookie(_cookieName) is not { } token)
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

    /// <summary>The name of this machine as the browser knows it. Older versions of Safari want it in the policy for a WebSocket.</summary>
    private static string GetHost(HttpRequest request) =>
        request["Host"] is { Length: < 100 } host && host.All(static character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or ':' or '[' or ']') ? host : "";

    private static void Write(Stream stream, WebServerAnswer answer, string host, bool isLast)
    {
        byte[] body = Encoding.UTF8.GetBytes(answer.Body);
        var head = new StringBuilder();
        head.Append(CultureInfo.InvariantCulture, $"HTTP/1.1 {answer.Status} {(answer.Status < 400 ? "OK" : "No")}\r\n");
        head.Append(CultureInfo.InvariantCulture, $"Content-Type: {answer.Type}; charset=utf-8\r\nContent-Length: {body.Length}\r\n");
        head.Append(CultureInfo.InvariantCulture, $"Content-Security-Policy: {Policy}{(host.Length > 0 ? $" wss://{host}" : "")}\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: same-origin\r\nCache-Control: no-store\r\n");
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

    private sealed record Session(string UserName, string Address, RemoteConnection? Connection)
    {
        public long LastUse { get; set; }
    }
}
