namespace TheSailOS.Core.Storage;

/// <summary>
/// The contents of a disk in memory. Only what was written takes room: the disk of a live system is nearly empty, and on a
/// small machine 16 MiB are missed everywhere else.
/// </summary>
/// <param name="size">The size of the disk in bytes.</param>
public sealed class SparseMemory(long size)
{
    private const int PieceSize = 64 * 1024;

    private readonly byte[]?[] _pieces = new byte[]?[(int)((size + PieceSize - 1) / PieceSize)];

    public long Size => size;

    /// <summary>The memory in use, in bytes.</summary>
    public long UsedMemory => _pieces.Count(static piece => piece is not null) * (long)PieceSize;

    /// <exception cref="IOException">It is outside of the disk.</exception>
    public void Read(long position, Span<byte> target)
    {
        Check(position, target.Length);
        while (target.Length > 0)
        {
            (int index, int offset, int length) = Find(position, target.Length);
            if (_pieces[index] is { } piece)
            {
                piece.AsSpan(offset, length).CopyTo(target);
            }
            else
            {
                target[..length].Clear();
            }

            position += length;
            target = target[length..];
        }
    }

    /// <exception cref="IOException">It is outside of the disk, or there is no memory left.</exception>
    public void Write(long position, ReadOnlySpan<byte> source)
    {
        Check(position, source.Length);
        while (source.Length > 0)
        {
            (int index, int offset, int length) = Find(position, source.Length);
            ReadOnlySpan<byte> part = source[..length];

            // Zeros are there already. Formatting writes nothing else.
            if (_pieces[index] is not null || part.ContainsAnyExcept((byte)0))
            {
                part.CopyTo((_pieces[index] ??= CreatePiece()).AsSpan(offset));
            }

            position += length;
            source = source[length..];
        }
    }

    private static byte[] CreatePiece()
    {
        try
        {
            return new byte[PieceSize];
        }
        catch (OutOfMemoryException exception)
        {
            throw new IOException("There is no memory left for the disk of the live system.", exception);
        }
    }

    private static (int Index, int Offset, int Length) Find(long position, int length)
    {
        int offset = (int)(position % PieceSize);
        return ((int)(position / PieceSize), offset, Math.Min(length, PieceSize - offset));
    }

    private void Check(long position, int length)
    {
        if (position < 0 || position > size - length)
        {
            throw new IOException("This is outside of the disk.");
        }
    }
}
