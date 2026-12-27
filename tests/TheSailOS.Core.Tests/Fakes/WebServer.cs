using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace TheSailOS.Core.Tests.Fakes;

/// <summary>
/// A small web server on this machine. It can break off and speak HTTPS with a certificate nobody knows. It has its own
/// threads: those of the pool may all be busy with other tests, and then the server would seem to be dead.
/// </summary>
internal sealed class WebServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly X509Certificate2? _certificate;
    private readonly ConcurrentDictionary<string, Page> _pages = new();
    private int _connections;

    public WebServer(X509Certificate2? certificate = null)
    {
        _certificate = certificate;
        _listener.Start();
        new Thread(Accept) { IsBackground = true }.Start();
    }

    /// <summary>How many times somebody has connected.</summary>
    public int Connections => Volatile.Read(ref _connections);

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>The requests, with their headers.</summary>
    public ConcurrentQueue<string> Requests { get; } = new();

    public Uri this[string path] => new($"{(_certificate is null ? "http" : "https")}://127.0.0.1:{Port}{path}");

    public void Add(string path, byte[] body, params string[] headers) => _pages[path] = new Page("200 OK", body, headers);

    public void Add(string path, string body, params string[] headers) => Add(path, Encoding.UTF8.GetBytes(body), headers);

    public void AddStatus(string path, string status, params string[] headers) => _pages[path] = new Page(status, [], headers);

    /// <summary>The connection breaks after so many bytes, the given number of times.</summary>
    public void BreakAfter(string path, int length, int times) => _pages[path] = _pages[path] with { BreakAfter = length, Breaks = new StrongCounter(times) };

    /// <summary>Waits this long after each piece.</summary>
    public void SlowDown(string path, TimeSpan delay) => _pages[path] = _pages[path] with { Delay = delay };

    public void Dispose() => _listener.Dispose();

    private void Accept()
    {
        try
        {
            while (true)
            {
                TcpClient client = _listener.AcceptTcpClient();
                Interlocked.Increment(ref _connections);
                new Thread(() => Serve(client)) { IsBackground = true }.Start();
            }
        }
        catch (Exception exception) when (exception is SocketException or InvalidOperationException)
        {
            // The test is over.
        }
    }

    private void Serve(TcpClient client)
    {
        try
        {
            using (client)
            {
                Stream stream = client.GetStream();
                if (_certificate is not null)
                {
                    var secure = new SslStream(stream);
                    secure.AuthenticateAsServer(_certificate);
                    stream = secure;
                }

                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                while (ReadRequest(reader) is { } request)
                {
                    Requests.Enqueue(request);
                    if (!Answer(stream, request))
                    {
                        return;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or System.Security.Authentication.AuthenticationException or SocketException or InvalidOperationException)
        {
            // The client went away.
        }
    }

    private static string? ReadRequest(StreamReader reader)
    {
        var request = new StringBuilder();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0)
            {
                // What was sent stands behind the headers.
                char[] body = new char[int.TryParse(Header(request.ToString().Split('\n'), "Content-Length"), out int length) ? length : 0];
                reader.ReadBlock(body);
                return body.Length > 0 ? request.Append('\n').Append(body).ToString() : request.ToString();
            }

            request.Append(line).Append('\n');
        }

        return null;
    }

    private bool Answer(Stream stream, string request)
    {
        string path = request.Split(' ')[1];
        Page page = _pages.GetValueOrDefault(path) ?? new Page("404 Not Found", Encoding.UTF8.GetBytes("nothing here"), []);
        int start = 0;
        string status = page.Status;
        string version = Header(page.Headers, "ETag");
        string wanted = Header(request.Split('\n'), "If-Range");
        if (Header(request.Split('\n'), "Range") is { Length: > 0 } range && page.Body.Length > 0 && (wanted.Length == 0 || wanted == version))
        {
            start = int.Parse(range["bytes=".Length..^1], CultureInfo.InvariantCulture);
            status = "206 Partial Content";
        }

        var head = new StringBuilder($"HTTP/1.1 {status}\r\n");
        foreach (string header in page.Headers)
        {
            head.Append(header).Append("\r\n");
        }

        if (start > 0)
        {
            head.Append(CultureInfo.InvariantCulture, $"Content-Range: bytes {start}-{page.Body.Length - 1}/{page.Body.Length}\r\n");
        }

        bool isChunked = Header(page.Headers, "Transfer-Encoding") == "chunked";
        if (!isChunked)
        {
            head.Append(CultureInfo.InvariantCulture, $"Content-Length: {page.Body.Length - start}\r\n");
        }

        stream.Write(Encoding.ASCII.GetBytes(head.Append("\r\n").ToString()));
        bool isBreaking = page.Breaks?.Take() == true;
        int end = isBreaking ? Math.Min(page.Body.Length, start + page.BreakAfter) : page.Body.Length;
        while (start < end)
        {
            int count = Math.Min(16 * 1024, end - start);
            if (isChunked)
            {
                stream.Write(Encoding.ASCII.GetBytes($"{count:x}\r\n"));
            }

            stream.Write(page.Body.AsSpan(start, count));
            if (isChunked)
            {
                stream.Write("\r\n"u8);
            }

            start += count;
            if (page.Delay > TimeSpan.Zero)
            {
                Thread.Sleep(page.Delay);
            }
        }

        if (isChunked)
        {
            stream.Write("0\r\n\r\n"u8);
        }

        return !isBreaking;
    }

    private static string Header(IEnumerable<string> lines, string name) =>
        lines.FirstOrDefault(line => line.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase)) is { } found ? found[(name.Length + 1)..].Trim() : "";

    private sealed record Page(string Status, byte[] Body, string[] Headers)
    {
        public int BreakAfter { get; init; }

        public StrongCounter? Breaks { get; init; }

        public TimeSpan Delay { get; init; }
    }

    private sealed class StrongCounter(int count)
    {
        private int _left = count;

        public bool Take() => Interlocked.Decrement(ref _left) >= 0;
    }
}
