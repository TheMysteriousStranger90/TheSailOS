using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Authentication;
using Org.BouncyCastle.Tls;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// The encrypted side of a server. It gives BouncyCastle one record after the other: a program that has little to send
/// puts the end of the handshake, the contents and its goodbye into one packet, and the class for TLS of
/// Cosmos.Network.Http then takes the goodbye for a failed handshake. The socket stays with whoever has opened it.
/// </summary>
internal sealed class SecureServerStream : Stream
{
    private const int HeaderSize = 5;

    /// <summary>The largest record that TLS 1.2 allows, which is more than TLS 1.3 does.</summary>
    private const int MaximumRecord = HeaderSize + (16 * 1024) + 2048;

    private readonly Socket _socket;
    private readonly int _timeoutMilliseconds;
    private readonly TlsServerProtocol _protocol = new();
    private readonly byte[] _input = new byte[MaximumRecord];
    private byte[] _output = [];
    private int _start;
    private int _end;
    private bool _hasEnded;

    private SecureServerStream(Socket socket, int timeoutMilliseconds)
    {
        _socket = socket;
        _timeoutMilliseconds = timeoutMilliseconds;
    }

    /// <summary>
    /// Whether something has arrived that the socket no longer knows about. Who waits for more has to ask here first,
    /// because one packet may bring several records.
    /// </summary>
    public bool HasInput => _protocol.ApplicationDataAvailable > 0 || _protocol.IsClosed || _hasEnded || _end > _start;

    /// <summary>
    /// Whether it ended in the middle of something, or with a reset instead of an end. Many programs say no goodbye, so an
    /// end without one is fine, but what came before a cut may be incomplete.
    /// </summary>
    public bool WasCutOff { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Shows the certificate to the client and agrees on the keys.</summary>
    /// <exception cref="AuthenticationException">The client does not want it, does not talk TLS, or takes too long.</exception>
    public static SecureServerStream Accept(Socket socket, ServerIdentity identity, int timeoutMilliseconds)
    {
        var stream = new SecureServerStream(socket, timeoutMilliseconds);
        try
        {
            stream.ShakeHands(identity);
            return stream;
        }
        catch (IOException exception)
        {
            stream.Dispose();
            throw new AuthenticationException("The client and this machine could not agree on an encryption.", exception);
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        while (count > 0 && _protocol.ApplicationDataAvailable == 0)
        {
            if (_protocol.IsClosed || _hasEnded)
            {
                return 0;
            }

            if (!TakeRecord(Environment.TickCount64 + _timeoutMilliseconds))
            {
                // Many programs leave without a goodbye. What counts is what the protocol above says about the length.
                _hasEnded = true;
            }
        }

        return count == 0 ? 0 : _protocol.ReadInput(buffer, offset, count);
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Guard(() => _protocol.WriteApplicationData(buffer, offset, count));
        SendOutput();
    }

    public override void Flush()
    {
        // Write sends everything.
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_protocol.IsClosed)
        {
            try
            {
                _protocol.Close();
                SendOutput();
            }
            catch (IOException)
            {
                // The goodbye is a courtesy, and the other side may have gone.
            }
        }

        base.Dispose(disposing);
    }

    private void ShakeHands(ServerIdentity identity)
    {
        // One limit for all of it: a stranger must not keep it going with a byte now and then.
        long end = Environment.TickCount64 + _timeoutMilliseconds;
        Guard(() => _protocol.Accept(new ServerTls(identity)));
        while (!_protocol.IsConnected)
        {
            if (_protocol.IsClosed || !TakeRecord(end))
            {
                throw new IOException("The client has gone.");
            }
        }
    }

    /// <summary>Waits for a whole record and decrypts it. <see langword="false"/> means that nothing more comes.</summary>
    private bool TakeRecord(long end)
    {
        if (!Fill(HeaderSize, end))
        {
            return false;
        }

        int size = HeaderSize + BinaryPrimitives.ReadUInt16BigEndian(_input.AsSpan(_start + 3));
        if (size > MaximumRecord)
        {
            throw new IOException("This is not TLS.");
        }

        if (!Fill(size, end))
        {
            return false;
        }

        int start = _start;
        _start += size;
        try
        {
            Guard(() => _protocol.OfferInput(_input, start, size));
        }
        finally
        {
            // An answer, or the reason why it ends here.
            TrySendOutput();
        }

        return true;
    }

    /// <summary>Receives until there are so many bytes.</summary>
    private bool Fill(int size, long end)
    {
        if (_start + size > _input.Length)
        {
            _input.AsSpan(_start, _end - _start).CopyTo(_input);
            (_start, _end) = (0, _end - _start);
        }

        while (_end - _start < size)
        {
            long left = end - Environment.TickCount64;
            try
            {
                if (left <= 0 || !_socket.Poll((int)Math.Min(left, 60_000) * 1000, SelectMode.SelectRead))
                {
                    if (left > 60_000)
                    {
                        continue;
                    }

                    throw new IOException("Nothing came for too long.", new SocketException((int)SocketError.TimedOut));
                }

                int count = _socket.Available == 0 ? 0 : _socket.Receive(_input, _end, _input.Length - _end, SocketFlags.None);
                if (count == 0)
                {
                    WasCutOff = _end > _start || IsReset();
                    return false;
                }

                _end += count;
            }
            catch (Exception exception) when (exception is not (IOException or OutOfMemoryException))
            {
                // The sockets of Cosmos throw a plain Exception when the other side has gone.
                throw new IOException("The connection was lost.", exception);
            }
        }

        return true;
    }

    /// <summary>Only asking for more tells an end from a reset.</summary>
    private bool IsReset()
    {
        try
        {
            return _socket.Receive(new byte[1], 0, 1, SocketFlags.None) < 0;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return true;
        }
    }

    private void TrySendOutput()
    {
        try
        {
            SendOutput();
        }
        catch (IOException) when (_protocol.IsClosed)
        {
            // The answer to a goodbye, which nobody may be there to hear.
        }
    }

    private void SendOutput()
    {
        int count = _protocol.GetAvailableOutputBytes();
        if (count == 0)
        {
            return;
        }

        if (_output.Length < count)
        {
            _output = new byte[count];
        }

        count = _protocol.ReadOutput(_output, 0, count);
        for (int sent = 0; sent < count;)
        {
            try
            {
                int now = _socket.Send(_output, sent, count - sent, SocketFlags.None);
                sent += now > 0 ? now : throw new SocketException((int)SocketError.ConnectionReset);
            }
            catch (Exception exception) when (exception is not (IOException or OutOfMemoryException))
            {
                throw new IOException("The connection was lost.", exception);
            }
        }
    }

    /// <summary>BouncyCastle throws many things at what a stranger sends.</summary>
    private static void Guard(Action action)
    {
        try
        {
            action();
        }
#pragma warning disable CA1031 // Whatever it is, the connection cannot go on, and the reason is kept.
        catch (Exception exception) when (exception is not OutOfMemoryException)
#pragma warning restore CA1031
        {
            throw new IOException("The encryption has failed.", exception);
        }
    }
}
