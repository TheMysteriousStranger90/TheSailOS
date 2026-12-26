namespace TheSailOS.Core.Tests.Network.Remote;

/// <summary>Keeps what is written until somebody wants an answer or closes it, then sends it in one piece.</summary>
internal sealed class HeldStream(Stream inner) : Stream
{
    private readonly MemoryStream _held = new();

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
        // The other side must get it in one piece, so this does nothing.
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        Send();
        return inner.Read(buffer, offset, count);
    }

    public override void Write(byte[] buffer, int offset, int count) => _held.Write(buffer, offset, count);

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Send();
            _held.Dispose();
            inner.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Send()
    {
        if (_held.Length > 0)
        {
            inner.Write(_held.GetBuffer(), 0, (int)_held.Length);
            _held.SetLength(0);
        }
    }
}
