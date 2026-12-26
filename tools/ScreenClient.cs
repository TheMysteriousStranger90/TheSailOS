// A browser for Test-Kernel.ps1: logs in, shows the desktop of the kernel in memory, and works with it.
// Compiled by PowerShell together with ScreenDecoder.cs of the unit tests.
using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using TheSailOS.Core.Tests.Network.Remote.Screen;

public sealed class ScreenClient : IDisposable
{
    private readonly ClientWebSocket _socket = new();
    private readonly byte[] _buffer = new byte[4 * 1024 * 1024];
    private Task<WebSocketReceiveResult>? _receiving;
    private ScreenDecoder _screen = new(0, 0);
    private int _length;
    private int _width;

    public int Frames { get; private set; }

    public long Bytes { get; private set; }

    public bool IsViewOnly { get; private set; }

    public string Copied { get; private set; } = "";

    public int EndReason { get; private set; }

    /// <summary>The certificate must be the one the system itself names. An empty page means that the login was refused.</summary>
    public static ScreenClient? Open(int port, string name, string password, string fingerprint)
    {
        bool IsRight(X509Certificate? certificate) => certificate?.GetCertHashString(HashAlgorithmName.SHA256) == fingerprint.Replace(":", "");
        var cookies = new CookieContainer();
        using var handler = new HttpClientHandler { CookieContainer = cookies, ServerCertificateCustomValidationCallback = (_, certificate, _, _) => IsRight(certificate) };
        using var http = new HttpClient(handler) { BaseAddress = new Uri($"https://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(60) };
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = name, ["password"] = password });
        if (!http.PostAsync("/login", form).Result.Content.ReadAsStringAsync().Result.Contains("/desktop.js"))
        {
            return null;
        }

        var client = new ScreenClient();
        client._socket.Options.Cookies = cookies;
        client._socket.Options.SetRequestHeader("Origin", $"https://127.0.0.1:{port}");
        client._socket.Options.RemoteCertificateValidationCallback = (_, certificate, _, _) => IsRight(certificate);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        client._socket.ConnectAsync(new Uri($"wss://127.0.0.1:{port}/screen"), limit.Token).Wait();
        return client;
    }

    public void Mouse(int x, int y, int buttons = 0) => Send([1, (byte)x, (byte)(x >> 8), (byte)y, (byte)(y >> 8), (byte)buttons, 0]);

    public void Click(int x, int y)
    {
        Mouse(x, y);
        Mouse(x, y, 1);
        Mouse(x, y);
    }

    public void Key(string code, string text = "", int modifiers = 0) => Send([3, (byte)modifiers, (byte)code.Length, .. Encoding.ASCII.GetBytes(code), .. Encoding.UTF8.GetBytes(text)]);

    /// <summary>As a phone does it: letters without places.</summary>
    public void Type(string text)
    {
        foreach (char letter in text)
        {
            Key("Unidentified", letter.ToString());
        }
    }

    public void Paste(string text)
    {
        Send([4, .. Encoding.UTF8.GetBytes(text)]);
        Key("KeyV", "", 2);
    }

    /// <summary>Shows what comes for so long, or until the first frame.</summary>
    /// <returns>How long it took.</returns>
    public double Watch(int milliseconds, bool untilFrame = false)
    {
        long start = Stopwatch.GetTimestamp();
        int frames = Frames;
        while (EndReason == 0 && !(untilFrame && Frames > frames))
        {
            int left = milliseconds - (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            _receiving ??= _socket.ReceiveAsync(new ArraySegment<byte>(_buffer, _length, _buffer.Length - _length), CancellationToken.None);
            if (left <= 0 || !_receiving.Wait(left))
            {
                break;
            }

            _length += _receiving.Result.Count;
            bool isComplete = _receiving.Result.EndOfMessage;
            _receiving = null;
            if (isComplete)
            {
                Show(_buffer.AsSpan(0, _length));
                _length = 0;
            }
        }

        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    /// <summary>Moves something in a circle with the button down.</summary>
    /// <returns>Frames in a second.</returns>
    public double Drag(int x, int y, int milliseconds)
    {
        Mouse(x, y);
        Mouse(x, y, 1);
        long start = Stopwatch.GetTimestamp();
        int frames = Frames;
        for (int i = 0; Stopwatch.GetElapsedTime(start).TotalMilliseconds < milliseconds; i++)
        {
            Mouse((int)(x + (90 * Math.Sin(i / 15.0))), (int)(y + 40 - (40 * Math.Cos(i / 15.0))), 1);
            Watch(16);
        }

        Mouse(x, y);
        return (Frames - frames) * 1000.0 / milliseconds;
    }

    /// <summary>How many pixels are not as in a picture of the real screen (PPM). The mouse is only on that one.</summary>
    public int CompareWith(string file)
    {
        byte[] picture = File.ReadAllBytes(file);
        int start = picture.Length - (_screen.Pixels.Length * 3), different = 0;
        for (int i = 0; i < _screen.Pixels.Length; i++)
        {
            int at = start + (i * 3);
            different += (_screen.Pixels[i] & 0xFFFFFF) == ((picture[at] << 16) | (picture[at + 1] << 8) | picture[at + 2]) ? 0 : 1;
        }

        return different;
    }

    public void Dispose() => _socket.Dispose();

    private void Show(ReadOnlySpan<byte> message)
    {
        Bytes += message.Length;
        ReadOnlySpan<byte> content = message.Length > 0 ? message[1..] : [];
        switch (message.Length > 0 ? message[0] : 0)
        {
            case 1:
                _width = message[1] | (message[2] << 8);
                _screen = new ScreenDecoder(_width, message[3] | (message[4] << 8));
                IsViewOnly = message[5] == 1;
                break;
            case 2 or 3:
                while (content.Length > 0)
                {
                    content = content[_screen.Decode(content)..];
                }

                if (message[0] == 3)
                {
                    Frames++;
                    Send([5]);
                }

                break;
            case 5:
                Copied = Encoding.UTF8.GetString(content);
                break;
            case 6:
                EndReason = message[1];
                break;
        }
    }

    private void Send(byte[] message) => _socket.SendAsync(message, WebSocketMessageType.Binary, true, CancellationToken.None).Wait();
}
