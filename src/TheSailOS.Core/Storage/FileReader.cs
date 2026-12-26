namespace TheSailOS.Core.Storage;

/// <summary>
/// Reads parts of a file. The rights were checked when it was opened, as with an open file elsewhere. Between two parts the
/// disk is free for others, and the file may change or disappear.
/// </summary>
public sealed class FileReader
{
    private readonly DiskStore _store;

    internal FileReader(DiskStore store, SailPath path, long length)
    {
        _store = store;
        Path = path;
        Length = length;
    }

    public SailPath Path { get; }

    /// <summary>How long the file was when it was opened.</summary>
    public long Length { get; }

    /// <summary>Told how many bytes were read.</summary>
    internal Action<int>? OnRead { get; init; }

    /// <returns>How many bytes there were; less than asked for only at the end.</returns>
    /// <exception cref="IOException">The file is gone.</exception>
    public int Read(long offset, Span<byte> target)
    {
        int count = _store.ReadAt(Path, offset, target);
        OnRead?.Invoke(count);
        return count;
    }
}
