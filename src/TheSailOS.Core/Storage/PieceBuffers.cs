namespace TheSailOS.Core.Storage;

/// <summary>
/// Large files are handled in pieces. The memory for them is used again: large arrays hardly find a place in a memory that
/// has been used for a while.
/// </summary>
internal static class PieceBuffers
{
    /// <summary>To reach a place in a file FAT looks at everything before it, so there are few pieces.</summary>
    public const int Size = 512 * 1024;
    private const int Kept = 6;

    private static readonly Stack<byte[]> s_free = new();

    public static byte[] Take()
    {
        lock (s_free)
        {
            return s_free.TryPop(out byte[]? buffer) ? buffer : new byte[Size];
        }
    }

    public static void GiveBack(byte[] buffer)
    {
        lock (s_free)
        {
            if (s_free.Count < Kept)
            {
                s_free.Push(buffer);
            }
        }
    }
}
