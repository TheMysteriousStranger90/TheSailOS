using Org.BouncyCastle.Crypto.Digests;

namespace TheSailOS.Core.Security;

/// <summary>SHA-256 without OpenSSL, which the class of .NET needs.</summary>
internal static class Sha256
{
    public static byte[] Compute(ReadOnlySpan<byte> data)
    {
        var digest = new Sha256Digest();
        digest.BlockUpdate(data);
        byte[] hash = new byte[digest.GetDigestSize()];
        digest.DoFinal(hash, 0);
        return hash;
    }
}
