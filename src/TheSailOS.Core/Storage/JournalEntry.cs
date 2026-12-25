using System.Text;
using Org.BouncyCastle.Crypto.Digests;

namespace TheSailOS.Core.Storage;

/// <summary>The new contents of one file on their way to it. The checksum tells whether all of them arrived.</summary>
internal sealed record JournalEntry(SailPath Path, byte[] Contents)
{
    private const int ChecksumLength = 32;

    public byte[] ToBytes()
    {
        // checksum, path, line feed (which no path contains), contents
        byte[] path = Encoding.UTF8.GetBytes(Path.Value + "\n");
        byte[] bytes = [.. new byte[ChecksumLength], .. path, .. Contents];
        ComputeChecksum(bytes).CopyTo(bytes, 0);
        return bytes;
    }

    /// <returns><see langword="null"/> if the entry is not complete.</returns>
    public static JournalEntry? TryParse(byte[] bytes)
    {
        int end = Array.IndexOf(bytes, (byte)'\n', Math.Min(ChecksumLength, bytes.Length));
        if (end < 0 || !ComputeChecksum(bytes).AsSpan().SequenceEqual(bytes.AsSpan(0, ChecksumLength)))
        {
            return null;
        }

        return new JournalEntry(SailPath.Parse(Encoding.UTF8.GetString(bytes[ChecksumLength..end])), bytes[(end + 1)..]);
    }

    private static byte[] ComputeChecksum(byte[] bytes)
    {
        var digest = new Sha256Digest();
        digest.BlockUpdate(bytes, ChecksumLength, bytes.Length - ChecksumLength);
        byte[] checksum = new byte[digest.GetDigestSize()];
        digest.DoFinal(checksum, 0);
        return checksum;
    }
}
