namespace TheSailOS.Core.Storage;

/// <summary>A file as a stream for the libraries of .NET. Between two reads the disk is free for others.</summary>
internal sealed class FileReaderStream(FileReader file) : Stream
{
    private readonly byte[] _buffer = new byte[64 * 1024];
    private long _start;
    private int _count;
    private long _position;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => file.Length;

    public override long Position
    {
        get => _position;
        set => _position = Math.Max(0, value);
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (_position < _start || _position >= _start + _count)
        {
            _start = _position;
            _count = file.Read(_position, _buffer);
        }

        int count = (int)Math.Min(buffer.Length, _start + _count - _position);
        _buffer.AsSpan((int)(_position - _start), count).CopyTo(buffer);
        _position += count;
        return count;
    }

    public override long Seek(long offset, SeekOrigin origin) => Position = origin switch
    {
        SeekOrigin.Current => _position + offset,
        SeekOrigin.End => Length + offset,
        _ => offset,
    };

    public override void Flush()
    {
        // Nothing is written.
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
