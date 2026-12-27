using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;

namespace TheSailOS.Core.Security;

/// <summary>
/// Encrypts and decrypts something whose result is known. If a secure connection breaks off, it tells a processor or an
/// emulator that calculates wrongly from data that were damaged on their way.
/// </summary>
public static class CipherCheck
{
    /// <summary>As much as one record of TLS holds.</summary>
    internal const int PieceSize = 16 * 1024;
    internal const int Pieces = 8;
    private const int TagBits = 128;

    /// <summary>What another implementation makes of <see cref="CreatePlain"/>; a test compares them.</summary>
    internal const string Expected = "4ADB2325ADC482561E799114068ED485E337321E1D6BC01ABE5DEFDBA0394B0E";

    /// <returns>How many of the pieces were wrong.</returns>
    public static int CountMistakes()
    {
        byte[] plain = CreatePlain();
        var digest = new Sha256Digest();
        int mistakes = 0;
        for (int i = 0; i < Pieces; i++)
        {
            byte[] secret = Run(isEncryption: true, i, plain);
            digest.BlockUpdate(secret, 0, secret.Length);
            try
            {
                mistakes += Run(isEncryption: false, i, secret).AsSpan().SequenceEqual(plain) ? 0 : 1;
            }
            catch (InvalidCipherTextException)
            {
                mistakes++;
            }
        }

        byte[] hash = new byte[digest.GetDigestSize()];
        digest.DoFinal(hash, 0);
        return mistakes + (Convert.ToHexString(hash) == Expected ? 0 : 1);
    }

    internal static byte[] CreatePlain()
    {
        byte[] plain = new byte[PieceSize];
        for (int i = 0; i < plain.Length; i++)
        {
            plain[i] = (byte)((i * 31) + (i >> 8));
        }

        return plain;
    }

    internal static byte[] CreateKey() => [.. Enumerable.Range(1, 16).Select(static i => (byte)(i * 7))];

    internal static byte[] CreateNonce(int number) => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, (byte)number];

    private static byte[] Run(bool isEncryption, int number, byte[] input)
    {
        var cipher = new GcmBlockCipher(AesUtilities.CreateEngine());
        cipher.Init(isEncryption, new AeadParameters(new KeyParameter(CreateKey()), TagBits, CreateNonce(number)));
        byte[] output = new byte[cipher.GetOutputSize(input.Length)];
        int length = cipher.ProcessBytes(input, 0, input.Length, output, 0);
        cipher.DoFinal(output, length);
        return output;
    }
}
