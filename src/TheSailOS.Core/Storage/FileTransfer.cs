namespace TheSailOS.Core.Storage;

/// <summary>A copy that is being made. It can be watched and cancelled from any thread.</summary>
public sealed class FileTransfer
{
    private long _done;
    private volatile bool _isCancelled;

    internal FileTransfer(string userName, SailPath source, SailPath target, long size)
    {
        UserName = userName;
        Source = source;
        Target = target;
        Size = size;
    }

    public string UserName { get; }

    public SailPath Source { get; }

    public SailPath Target { get; }

    /// <summary>In bytes.</summary>
    public long Size { get; }

    /// <summary>In bytes.</summary>
    public long Done => Interlocked.Read(ref _done);

    public bool IsCancelled => _isCancelled;

    /// <summary>Ends it after the piece that is being copied. Nothing of the copy stays.</summary>
    public void Cancel() => _isCancelled = true;

    internal void Add(int bytes) => Interlocked.Add(ref _done, bytes);
}
