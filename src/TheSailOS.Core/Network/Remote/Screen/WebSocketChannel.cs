using System.Buffers.Binary;
using System.Text;
using Org.BouncyCastle.Crypto.Digests;

namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>
/// The server's side of a WebSocket (RFC 6455): messages in both directions over a connection that began with HTTP. For
/// one thread only, as the encryption below it.
/// </summary>
internal sealed class WebSocketChannel
{
    public const int MaximumMessage = 1024 * 1024;

    private const string Secret = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
    private const int Last = 0x80;
    private const int Masked = 0x80;
    private const int Continuation = 0;
    private const int TextMessage = 1;
    private const int BinaryMessage = 2;
    private const int CloseMessage = 8;
    private const int Ping = 9;
    private const int Pong = 10;
    private const int LargestControl = 125;

    /// <summary>The longest beginning of a message this side writes.</summary>
    public const int HeaderSize = 10;

    private readonly Stream _stream;
    private readonly byte[] _head = new byte[14];
    private byte[] _message = [];
    private int _length;

    private WebSocketChannel(Stream stream) => _stream = stream;

    /// <summary>Agrees to the change from HTTP.</summary>
    /// <returns><see langword="null"/> if the request asks for something else.</returns>
    public static WebSocketChannel? Accept(Stream stream, HttpRequest request)
    {
        string key = request["Sec-WebSocket-Key"];
        if (request.Method != "GET" || !request["Upgrade"].Equals("websocket", StringComparison.OrdinalIgnoreCase)
            || request["Sec-WebSocket-Version"] != "13" || key.Length != 24 || key.Any(char.IsControl))
        {
            return null;
        }

        byte[] answer = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {GetProof(key)}\r\n\r\n");
        stream.Write(answer, 0, answer.Length);
        return new WebSocketChannel(stream);
    }

    /// <summary>Waits for some bytes, and for the rest of a message if it was the end of one.</summary>
    /// <returns>
    /// The message; it is gone with the next call. An empty one was only a sign of life or a part, and
    /// <see langword="null"/> means that the browser has left.
    /// </returns>
    /// <exception cref="InvalidDataException">This is no WebSocket, or too much.</exception>
    public ReadOnlyMemory<byte>? Read()
    {
        _stream.ReadExactly(_head, 0, 2);
        int kind = _head[0] & 0x0F;
        bool isLast = (_head[0] & Last) != 0;
        long length = _head[1] & 0x7F;

        // A browser always hides what it sends, and none of the extensions were agreed on.
        if ((_head[1] & Masked) == 0 || (_head[0] & 0x70) != 0 || (kind >= CloseMessage && (!isLast || length > LargestControl)))
        {
            throw new InvalidDataException("This is no WebSocket.");
        }

        if (length == 126)
        {
            _stream.ReadExactly(_head, 0, 2);
            length = BinaryPrimitives.ReadUInt16BigEndian(_head);
        }
        else if (length == 127)
        {
            _stream.ReadExactly(_head, 0, 8);
            length = BinaryPrimitives.ReadInt64BigEndian(_head);
        }

        bool isControl = kind >= CloseMessage;
        int start = isControl ? 0 : _length;
        if (length < 0 || start + length > MaximumMessage)
        {
            throw new InvalidDataException("The message is too large.");
        }

        _stream.ReadExactly(_head, 0, 4);
        uint mask = BinaryPrimitives.ReadUInt32LittleEndian(_head);
        byte[] target = isControl ? new byte[length] : MakeRoom(start + (int)length);
        _stream.ReadExactly(target, start, (int)length);
        for (int i = 0; i < length; i++)
        {
            target[start + i] ^= (byte)(mask >> (8 * (i & 3)));
        }

        switch (kind)
        {
            case CloseMessage:
                Send(CloseMessage, target.AsSpan(0, Math.Min((int)length, 2)));
                return null;
            case Ping:
                Send(Pong, target);
                return ReadOnlyMemory<byte>.Empty;
            case Pong:
                return ReadOnlyMemory<byte>.Empty;
            case Continuation or TextMessage or BinaryMessage when (kind == Continuation) == (start > 0):
                _length = isLast ? 0 : start + (int)length;
                return isLast ? target.AsMemory(0, start + (int)length) : ReadOnlyMemory<byte>.Empty;
            default:
                throw new InvalidDataException("This is no WebSocket.");
        }
    }

    /// <summary>Sends a message that begins <see cref="HeaderSize"/> bytes after the start of a buffer, without copying it.</summary>
    /// <param name="buffer">The bytes before the message are overwritten.</param>
    /// <param name="length">Of the message.</param>
    public void Write(byte[] buffer, int length)
    {
        int size = length <= LargestControl ? 2 : length <= ushort.MaxValue ? 4 : HeaderSize;
        int start = HeaderSize - size;
        WriteHeader(buffer.AsSpan(start), BinaryMessage, length);
        _stream.Write(buffer, start, size + length);
    }

    /// <summary>Says goodbye.</summary>
    public void Close() => Send(CloseMessage, [0x03, 0xE8]);

    /// <summary>The answer that proves that this server knows what a WebSocket is.</summary>
    internal static string GetProof(string key)
    {
        // Prescribed by the protocol. It protects nothing.
        var digest = new Sha1Digest();
        byte[] text = Encoding.ASCII.GetBytes(key + Secret);
        digest.BlockUpdate(text, 0, text.Length);
        byte[] hash = new byte[digest.GetDigestSize()];
        digest.DoFinal(hash, 0);
        return Convert.ToBase64String(hash);
    }

    private static void WriteHeader(Span<byte> target, int kind, int length)
    {
        target[0] = (byte)(Last | kind);
        if (length <= LargestControl)
        {
            target[1] = (byte)length;
        }
        else if (length <= ushort.MaxValue)
        {
            target[1] = 126;
            BinaryPrimitives.WriteUInt16BigEndian(target[2..], (ushort)length);
        }
        else
        {
            target[1] = 127;
            BinaryPrimitives.WriteInt64BigEndian(target[2..], length);
        }
    }

    private void Send(int kind, ReadOnlySpan<byte> content)
    {
        byte[] all = new byte[2 + content.Length];
        WriteHeader(all, kind, content.Length);
        content.CopyTo(all.AsSpan(2));
        _stream.Write(all, 0, all.Length);
    }

    private byte[] MakeRoom(int size)
    {
        if (_message.Length < size)
        {
            Array.Resize(ref _message, Math.Max(size, 1024));
        }

        return _message;
    }
}
