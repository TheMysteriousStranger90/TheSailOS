using System.Net;
using System.Net.WebSockets;
using System.Text;

namespace TheSailOS.Core.Tests.Network.Remote.Screen;

/// <summary>A browser that shows the desktop, without a window. It trusts only the certificate it was told.</summary>
internal sealed class DesktopBrowser : IDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);
    private readonly ClientWebSocket _socket = new();
    private readonly byte[] _buffer = new byte[1024 * 1024];
    private readonly string _address;

    private DesktopBrowser(string address) => _address = address;

    public ScreenDecoder Screen { get; private set; } = new(0, 0);

    public bool IsViewOnly { get; private set; }

    public string? Cursor { get; private set; }

    public string? Clipboard { get; private set; }

    public int? EndReason { get; private set; }

    /// <summary>Logs in and opens the desktop.</summary>
    /// <param name="port">The port of the server on this computer.</param>
    /// <param name="fingerprint">Of the certificate, with colons.</param>
    /// <param name="name">The user.</param>
    /// <param name="password">The password.</param>
    /// <param name="origin">The page that opens the connection, if it is another one.</param>
    public static async Task<DesktopBrowser> OpenAsync(int port, string fingerprint, string name, string password, string? origin = null)
    {
        var browser = new DesktopBrowser($"127.0.0.1:{port}");
        var cookies = new CookieContainer();
#pragma warning disable CA5400 // It has signed its certificate itself, so the fingerprint is compared.
        using var handler = new HttpClientHandler { CookieContainer = cookies, ServerCertificateCustomValidationCallback = (_, certificate, _, _) => certificate?.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256) == fingerprint.Replace(":", "", StringComparison.Ordinal) };
#pragma warning restore CA5400
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://" + browser._address), Timeout = s_timeout };
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = name, ["password"] = password });
        string page = await (await client.PostAsync("/login", form)).Content.ReadAsStringAsync();
        Assert.Contains("/desktop.js", page, StringComparison.Ordinal);

        browser._socket.Options.Cookies = cookies;
        browser._socket.Options.SetRequestHeader("Origin", origin ?? "https://" + browser._address);
        browser._socket.Options.RemoteCertificateValidationCallback = (_, certificate, _, _) => certificate?.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256) == fingerprint.Replace(":", "", StringComparison.Ordinal);
        using var limit = new CancellationTokenSource(s_timeout);
        await browser._socket.ConnectAsync(new Uri($"wss://{browser._address}/screen"), limit.Token);
        return browser;
    }

    public Task SendMouseAsync(int x, int y, int buttons = 0) => SendAsync([1, (byte)x, (byte)(x >> 8), (byte)y, (byte)(y >> 8), (byte)buttons, 0]);

    public Task SendKeyAsync(string code, string text = "", int modifiers = 0) => SendAsync([3, (byte)modifiers, (byte)code.Length, .. Encoding.ASCII.GetBytes(code), .. Encoding.UTF8.GetBytes(text)]);

    public Task SendClipboardAsync(string text) => SendAsync([4, .. Encoding.UTF8.GetBytes(text)]);

    /// <summary>Handles messages until something is as expected.</summary>
    public async Task ReadUntilAsync(Func<bool> condition)
    {
        using var limit = new CancellationTokenSource(s_timeout);
        while (!condition())
        {
            Assert.Null(EndReason);
            await ReadAsync(limit.Token);
        }
    }

    public void Dispose() => _socket.Dispose();

    private async Task SendAsync(byte[] message) => await _socket.SendAsync(message, WebSocketMessageType.Binary, endOfMessage: true, CancellationToken.None);

    private async Task ReadAsync(CancellationToken limit)
    {
        int length = 0;
        WebSocketReceiveResult part;
        do
        {
            part = await _socket.ReceiveAsync(new ArraySegment<byte>(_buffer, length, _buffer.Length - length), limit);
            length += part.Count;
        }
        while (!part.EndOfMessage);

        ReadOnlyMemory<byte> content = _buffer.AsMemory(1, Math.Max(0, length - 1));
        switch (_buffer[0])
        {
            case 1:
                Screen = new ScreenDecoder(_buffer[1] | (_buffer[2] << 8), _buffer[3] | (_buffer[4] << 8));
                IsViewOnly = _buffer[5] == 1;
                break;
            case 2 or 3:
                bool isEnd = _buffer[0] == 3;
                while (content.Length > 0)
                {
                    content = content[Screen.Decode(content.Span)..];
                }

                if (isEnd)
                {
                    await SendAsync([5]);
                }

                break;
            case 4:
                Cursor = Encoding.UTF8.GetString(content.Span);
                break;
            case 5:
                Clipboard = Encoding.UTF8.GetString(content.Span);
                break;
            case 6:
                EndReason = _buffer[1];
                break;
        }
    }
}
