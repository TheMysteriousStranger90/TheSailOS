using System.Security.Cryptography;
using TheSailOS.Core.Security;

namespace TheSailOS.Core.Tests.Security;

public sealed class CipherCheckTests
{
    [Fact]
    public void Expected_IsWhatWindowsCalculates()
    {
        using var aes = new AesGcm(CipherCheck.CreateKey(), 16);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] plain = CipherCheck.CreatePlain();
        for (int i = 0; i < CipherCheck.Pieces; i++)
        {
            byte[] secret = new byte[plain.Length];
            byte[] tag = new byte[16];
            aes.Encrypt(CipherCheck.CreateNonce(i), plain, secret, tag);
            hash.AppendData(secret);
            hash.AppendData(tag);
        }

        Assert.Equal(CipherCheck.Expected, Convert.ToHexString(hash.GetHashAndReset()));
        Assert.Equal(0, CipherCheck.CountMistakes());
    }
}
