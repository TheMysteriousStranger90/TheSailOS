using System.Buffers.Binary;
using System.Text;

namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>
/// Turns what happens on the desktop into messages for the page. The first byte says what follows; the script of
/// <see cref="DesktopPage"/> knows the same numbers.
/// </summary>
internal sealed class ScreenSender(int width, int height)
{
    private const byte Hello = 1;
    private const byte PartOfFrame = 2;
    private const byte EndOfFrame = 3;
    private const byte Cursor = 4;
    private const byte Clipboard = 5;
    private const byte Goodbye = 6;

    /// <summary>A message goes out when it has this size, so that a large picture appears piece by piece.</summary>
    private const int EnoughForMessage = 32 * 1024;

    private readonly ScreenEncoder _encoder = new(width, height);
    private readonly List<ScreenArea> _areas = [];

    /// <summary>Kept and used again. In front is room for the header of the WebSocket.</summary>
    private readonly byte[] _buffer = new byte[WebSocketChannel.HeaderSize + 1 + EnoughForMessage + ScreenEncoder.GetLargestSize(new ScreenArea(0, 0, RemoteScreen.LargestArea, 1))];

    public int Width => width;

    public int Height => height;

    /// <summary>Tells a new browser how large the screen is. It starts with a black one.</summary>
    public void SendHello(WebSocketChannel channel, bool isViewOnly)
    {
        _encoder.Reset();
        Span<byte> content = _buffer.AsSpan(WebSocketChannel.HeaderSize);
        content[0] = Hello;
        BinaryPrimitives.WriteUInt16LittleEndian(content[1..], (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(content[3..], (ushort)height);
        content[5] = isViewOnly ? (byte)1 : (byte)0;
        channel.Write(_buffer, 6);
    }

    /// <summary>Sends what has changed.</summary>
    /// <returns>Whether there was something. The browser answers when it has drawn it.</returns>
    public bool SendChanges(WebSocketChannel channel, RemoteScreen screen, ScreenViewer viewer)
    {
        ReadOnlySpan<int> picture = screen.TakeChanges(viewer, (width, height), _areas);
        int length = 1;
        bool hasSent = false;
        foreach (ScreenArea area in _areas)
        {
            length += _encoder.Encode(picture, area, _buffer.AsSpan(WebSocketChannel.HeaderSize + length));
            if (length > EnoughForMessage)
            {
                Send(PartOfFrame);
            }
        }

        if (hasSent || length > 1)
        {
            Send(EndOfFrame);
        }

        return hasSent;

        void Send(byte kind)
        {
            _buffer[WebSocketChannel.HeaderSize] = kind;
            channel.Write(_buffer, length);
            length = 1;
            hasSent = true;
        }
    }

    /// <summary>The shape of the mouse, and what was copied.</summary>
    public static void SendNews(WebSocketChannel channel, RemoteScreen screen, ScreenViewer viewer)
    {
        (string? cursor, string? clipboard) = screen.TakeNews(viewer);
        if (cursor is not null)
        {
            SendText(channel, Cursor, cursor);
        }

        if (clipboard is not null)
        {
            SendText(channel, Clipboard, clipboard);
        }
    }

    public static void SendGoodbye(WebSocketChannel channel, ScreenEnd reason)
    {
        byte[] message = new byte[WebSocketChannel.HeaderSize + 2];
        message[^2] = Goodbye;
        message[^1] = (byte)reason;
        channel.Write(message, 2);
        channel.Close();
    }

    private static void SendText(WebSocketChannel channel, byte kind, string text)
    {
        byte[] message = [.. new byte[WebSocketChannel.HeaderSize], kind, .. Encoding.UTF8.GetBytes(text)];
        channel.Write(message, message.Length - WebSocketChannel.HeaderSize);
    }
}
