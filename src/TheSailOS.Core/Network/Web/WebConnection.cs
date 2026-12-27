using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using TheSailOS.Core.Shell.Commands.Network;

namespace TheSailOS.Core.Network.Web;

/// <summary>A connection to a web server. It is used again for the next question if that comes soon.</summary>
internal sealed class WebConnection : IDisposable
{
    private const int BufferSize = 16 * 1024;
    private const int MaximumHeadLength = 256 * 1024;
    private const int MaximumKept = 6;

    /// <summary>Servers close connections after 5 seconds or more. One that is closed on the other side costs more time than a new one.</summary>
    private const long KeepMilliseconds = 4000;

    /// <summary>A server may have several addresses, and some may not answer.</summary>
    private const int MaximumAddresses = 2;

    private static readonly Lock s_lock = new();
    private static readonly List<WebConnection> s_kept = [];

    private readonly string _key;
    private readonly Socket _socket;
    private readonly Stream _stream;
    private readonly byte[] _buffer = new byte[BufferSize];
    private int _start;
    private int _end;
    private long _keptAt;

    private WebConnection(string key, Socket socket, Stream stream)
    {
        _key = key;
        _socket = socket;
        _stream = stream;
    }

    /// <summary>Whether the server is in the local network.</summary>
    public bool IsLocal { get; private init; }

    /// <summary>Whether it has answered a question before.</summary>
    public bool IsUsed { get; private set; }

    /// <param name="address">Whom to talk to.</param>
    /// <param name="mayBeUsed">Whether a connection that was kept is welcome.</param>
    /// <param name="timeoutMilliseconds">How long to wait for each piece.</param>
    /// <param name="refusesLocal">Whether servers in the local network are refused.</param>
    public static WebConnection Open(Uri address, bool mayBeUsed, int timeoutMilliseconds, bool refusesLocal = false)
    {
        string key = address.GetLeftPart(UriPartial.Authority);
        if (Take(key) is { } kept)
        {
            if (mayBeUsed && !(refusesLocal && kept.IsLocal))
            {
                return kept;
            }

            kept.Dispose();
        }

        Socket socket = Connect(address, refusesLocal, out bool isLocal);
        try
        {
            Stream stream = WebAddress.IsSecure(address)
                ? SecureChannel.Open(socket, address.Host, timeoutMilliseconds)
                : new NetworkStream(socket, ownsSocket: false) { ReadTimeout = timeoutMilliseconds, WriteTimeout = timeoutMilliseconds };
            return new WebConnection(key, socket, stream) { IsLocal = isLocal };
        }
        catch
        {
            socket.Close();
            throw;
        }
    }

    public void Send(string text, byte[]? body = null)
    {
        // Together in one piece, or some servers wait for the second one.
        byte[] bytes = [.. Encoding.ASCII.GetBytes(text), .. body ?? []];
        _stream.Write(bytes, 0, bytes.Length);
        _stream.Flush();
    }

    public WebHead ReadHead()
    {
        int length = 0;
        while (true)
        {
            string line = ReadLine(ref length);

            // Such as "HTTP/1.1 200 OK". The words at the end may be missing.
            string[] parts = line.Split(' ', 3);
            if (parts.Length < 2 || !parts[0].StartsWith("HTTP/1.", StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int status))
            {
                throw new InvalidDataException("This is no answer of a web server.");
            }

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var cookies = new List<string>();
            while (ReadLine(ref length) is { Length: > 0 } header)
            {
                int colon = header.IndexOf(':', StringComparison.Ordinal);
                if (colon > 0)
                {
                    string name = header[..colon].Trim();
                    string value = header[(colon + 1)..].Trim();
                    if (name.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
                    {
                        cookies.Add(value);
                        continue;
                    }

                    headers[name] = headers.TryGetValue(name, out string? before) ? $"{before}, {value}" : value;
                }
            }

            // "Wait a moment": the real answer follows.
            if (status >= 200)
            {
                IsUsed = true;
                return new WebHead(status, parts.Length > 2 ? parts[2] : "", headers) { Cookies = cookies };
            }
        }
    }

    public string ReadLine(ref int length)
    {
        var line = new StringBuilder();
        while (true)
        {
            if (_start == _end && !Fill())
            {
                throw new EndOfStreamException("The server has closed the connection.");
            }

            int end = Array.IndexOf(_buffer, (byte)'\n', _start, _end - _start);
            int stop = end < 0 ? _end : end;
            length += stop - _start + 1;
            if (length > MaximumHeadLength)
            {
                throw new InvalidDataException("The server says too much before the contents.");
            }

            line.Append(Encoding.Latin1.GetString(_buffer, _start, stop - _start));
            _start = end < 0 ? _end : end + 1;
            if (end >= 0)
            {
                return line.ToString().TrimEnd('\r');
            }
        }
    }

    /// <returns>0 if the server has closed the connection.</returns>
    public int Read(Span<byte> target)
    {
        if (_start == _end && !Fill())
        {
            return 0;
        }

        int count = Math.Min(target.Length, _end - _start);
        _buffer.AsSpan(_start, count).CopyTo(target);
        _start += count;
        return count;
    }

    /// <summary>The answer was read to its end. Keeps the connection for the next question.</summary>
    public void Keep()
    {
        if (_start != _end)
        {
            // More than was announced. Whatever that is, it is no beginning of an answer.
            Dispose();
            return;
        }

        _keptAt = Environment.TickCount64;
        WebConnection? old = null;
        lock (s_lock)
        {
            s_kept.Add(this);
            if (s_kept.Count > MaximumKept)
            {
                old = s_kept[0];
                s_kept.RemoveAt(0);
            }
        }

        old?.Dispose();
    }

    public void Dispose()
    {
        try
        {
            _stream.Dispose();
            _socket.Close();
        }
#pragma warning disable CA1031 // Saying goodbye to a server that is gone already may fail in any way.
        catch (Exception)
#pragma warning restore CA1031
        {
            // Nothing is left to do.
        }
    }

    private static WebConnection? Take(string key)
    {
        WebConnection? found = null;
        var old = new List<WebConnection>();
        lock (s_lock)
        {
            for (int i = s_kept.Count - 1; i >= 0; i--)
            {
                WebConnection connection = s_kept[i];
                if (Environment.TickCount64 - connection._keptAt > KeepMilliseconds)
                {
                    old.Add(connection);
                    s_kept.RemoveAt(i);
                }
                else if (found is null && connection._key == key)
                {
                    found = connection;
                    s_kept.RemoveAt(i);
                }
            }
        }

        old.ForEach(static connection => connection.Dispose());
        return found;
    }

    private static Socket Connect(Uri address, bool refusesLocal, out bool isLocal)
    {
        IPAddress[] all = AddressText.TryParse(address.Host, out IPAddress? own) ? [own] : HostName.ResolveAll(address.IdnHost);
        for (int i = 0; ; i++)
        {
            isLocal = WebSite.IsLocal(all[i]);
            if (isLocal && refusesLocal)
            {
                throw new WebFailedException(WebFailure.Refused, $"A page from the internet must not reach {address.Host}");
            }

            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                socket.Connect(new IPEndPoint(all[i], address.Port));
                return socket;
            }
            catch
            {
                socket.Close();
                if (i + 1 >= Math.Min(all.Length, MaximumAddresses))
                {
                    throw;
                }
            }
        }
    }

    private bool Fill()
    {
        _start = 0;
        _end = _stream.Read(_buffer, 0, _buffer.Length);
        return _end > 0;
    }
}
