using System.Globalization;

namespace TheSailOS.Core.Network.Web;

/// <summary>The contents of an answer. Its end is known by its length, by the last of its pieces, or by the end of the connection.</summary>
internal sealed class WebBody : Stream
{
    private readonly WebConnection _connection;
    private readonly bool _isInPieces;
    private readonly bool _canKeep;

    /// <summary>What is left, of a piece or of everything; -1 if nobody knows.</summary>
    private long _left;
    private bool _isOver;
    private bool _isClosed;

    /// <exception cref="InvalidDataException">The server makes no sense.</exception>
    public WebBody(WebConnection connection, WebHead head, bool hasContents = true)
    {
        // These say how long something is that does not come.
        bool isEmpty = !hasContents || head.Status is 204 or 304;
        _connection = connection;
        _isInPieces = !isEmpty && head["Transfer-Encoding"].Contains("chunked", StringComparison.OrdinalIgnoreCase);
        _left = _isInPieces || isEmpty ? 0 : -1;
        if (!_isInPieces && !isEmpty && head["Content-Length"] is { Length: > 0 } text)
        {
            // The same length may be there twice.
            _left = long.TryParse(text.Split(',')[0], NumberStyles.None, CultureInfo.InvariantCulture, out long length)
                ? length
                : throw new InvalidDataException("The server gives a length that is no number.");
            Announced = _left;
        }

        _canKeep = (_isInPieces || _left >= 0) && !head["Connection"].Contains("close", StringComparison.OrdinalIgnoreCase);
        if (_left == 0 && !_isInPieces)
        {
            Finish();
        }
    }

    /// <summary>The length the server has announced, or <see langword="null"/>.</summary>
    public long? Announced { get; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (_isOver || buffer.Length == 0 || (_isInPieces && _left == 0 && !BeginPiece()))
        {
            return 0;
        }

        int count = _connection.Read(_left < 0 ? buffer : buffer[..(int)Math.Min(buffer.Length, _left)]);
        if (count == 0)
        {
            _isOver = _left < 0;
            return _isOver ? 0 : throw new EndOfStreamException("The connection was closed before the end.");
        }

        if (_left > 0)
        {
            _left -= count;
            if (_left == 0)
            {
                if (_isInPieces)
                {
                    int length = 0;
                    _connection.ReadLine(ref length);
                }
                else
                {
                    Finish();
                }
            }
        }

        return count;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isClosed)
        {
            _isClosed = true;
            _connection.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <returns>False after the last one.</returns>
    private bool BeginPiece()
    {
        int length = 0;
        string size = _connection.ReadLine(ref length).Split(';')[0].Trim();
        if (!long.TryParse(size, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _left) || _left < 0)
        {
            throw new InvalidDataException("The pieces of the contents make no sense.");
        }

        if (_left > 0)
        {
            return true;
        }

        while (_connection.ReadLine(ref length).Length > 0)
        {
            // Headers may follow. Nobody needs them.
        }

        Finish();
        return false;
    }

    private void Finish()
    {
        _isOver = true;
        if (_canKeep && !_isClosed)
        {
            _isClosed = true;
            _connection.Keep();
        }
    }
}
