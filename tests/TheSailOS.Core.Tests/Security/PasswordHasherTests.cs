using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using TheSailOS.Core.Security;

namespace TheSailOS.Core.Tests.Security;

public sealed class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new(memoryKib: 64, iterations: 1);

    [Fact]
    public void Hash_SamePasswordTwice_GivesDifferentHashesThatBothVerify()
    {
        string first = _hasher.Hash("пароль è lungo");
        string second = _hasher.Hash("пароль è lungo");

        Assert.NotEqual(first, second);
        Assert.StartsWith("$argon2id$v=19$m=64,t=1,p=1$", first, StringComparison.Ordinal);
        Assert.True(PasswordHasher.Verify("пароль è lungo", first));
        Assert.True(PasswordHasher.Verify("пароль è lungo", second));
        Assert.False(PasswordHasher.Verify("пароль e lungo", first));
    }

    /// <summary>The test vector of RFC 9106, section 5.3: proves that the library computes real Argon2id.</summary>
    [Fact]
    public void Argon2id_ReferenceVector_Matches()
    {
        var generator = new Argon2BytesGenerator();
        generator.Init(new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13).WithMemoryAsKB(32).WithIterations(3).WithParallelism(4)
            .WithSalt([.. Enumerable.Repeat((byte)2, 16)])
            .WithSecret([.. Enumerable.Repeat((byte)3, 8)])
            .WithAdditional([.. Enumerable.Repeat((byte)4, 12)])
            .Build());
        byte[] tag = new byte[32];

        generator.GenerateBytes([.. Enumerable.Repeat((byte)1, 32)], tag);

        Assert.Equal("0D640DF58D78766C08C037A34A8B53C9D01EF0452D75B65EB52520E96B01E659", Convert.ToHexString(tag));
    }

    [Fact]
    public void Verify_LegacyHash_WorksOnceItIsWrapped()
    {
        string old = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes("admin")));

        string stored = PasswordHasher.FromLegacyHash(old)!;

        Assert.True(PasswordHasher.Verify("admin", stored));
        Assert.False(PasswordHasher.Verify("Admin", stored));
        Assert.True(_hasher.NeedsRehash(stored));
    }

    [Theory]
    [InlineData("")]
    [InlineData("$argon2id$v=19$m=999999999,t=1,p=1$AAAAAAAAAAAAAAAAAAAAAA==$AAAA")]
    [InlineData("$argon2id$v=19$m=64,t=1,p=1$not base64$AAAA")]
    [InlineData("$argon2id$v=19$m=64,t=1,p=1$AAAAAAAAAAAAAAAAAAAAAA==$")]
    [InlineData("password")]
    public void Verify_DamagedHash_IsNeverRight(string stored)
    {
        Assert.False(PasswordHasher.Verify("password", stored));
    }

    [Fact]
    public void NeedsRehash_WeakerSettings_IsTrue()
    {
        string stored = _hasher.Hash("whatever");

        Assert.False(_hasher.NeedsRehash(stored));
        Assert.True(new PasswordHasher(memoryKib: 128, iterations: 1).NeedsRehash(stored));
    }
}
