using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace TheSailOS.Core.Security;

/// <summary>
/// Turns passwords into Argon2id hashes with a random salt, written in the usual
/// <c>$argon2id$v=19$m=...,t=...,p=1$salt$hash</c> form, so the cost can be raised later.
/// </summary>
/// <param name="memoryKib">Memory for one hash. More makes guessing on graphics cards harder.</param>
/// <param name="iterations">Passes over that memory.</param>
public sealed class PasswordHasher(int memoryKib = PasswordHasher.DefaultMemoryKib, int iterations = PasswordHasher.DefaultIterations)
{
    /// <summary>One of the equivalent minimum settings recommended by OWASP.</summary>
    public const int DefaultMemoryKib = 7 * 1024;

    public const int DefaultIterations = 5;

    private const string Argon2Prefix = "$argon2id$";
    private const string LegacyPrefix = "$sha256$";
    private const int SaltLength = 16;
    private const int HashLength = 32;

    // Bounds for stored values: a damaged database must not make the kernel allocate all its memory.
    private const int MaxMemoryKib = 256 * 1024;
    private const int MaxIterations = 100;

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltLength);
        byte[] hash = Compute(password, salt, memoryKib, iterations);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Argon2Prefix}v=19$m={memoryKib},t={iterations},p=1${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}");
    }

    public static bool Verify(string password, string stored)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(stored);

        if (stored.StartsWith(LegacyPrefix, StringComparison.Ordinal))
        {
            return FixedTimeEquals(ComputeLegacy(password), stored[LegacyPrefix.Length..]);
        }

        return TryParse(stored, out int memory, out int passes, out byte[] salt, out byte[] expected)
            && CryptographicOperations.FixedTimeEquals(Compute(password, salt, memory, passes), expected);
    }

    /// <summary>Whether the hash is older or weaker than what <see cref="Hash"/> makes now.</summary>
    public bool NeedsRehash(string stored) =>
        !TryParse(stored, out int memory, out int passes, out _, out _) || memory < memoryKib || passes < iterations;

    /// <summary>Wraps an unsalted SHA-256 hash of TheSailOS 0.0.4. It is replaced at the next login.</summary>
    /// <returns><see langword="null"/> if the text is not such a hash.</returns>
    internal static string? FromLegacyHash(string sha256) =>
        sha256.Length == 64 && sha256.All(char.IsAsciiHexDigit) ? LegacyPrefix + sha256.ToUpperInvariant() : null;

    private static byte[] Compute(string password, byte[] salt, int memory, int passes)
    {
        var generator = new Argon2BytesGenerator();
        generator.Init(new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13)
            .WithSalt(salt)
            .WithMemoryAsKB(memory)
            .WithIterations(passes)
            .WithParallelism(1)
            .Build());

        byte[] secret = Encoding.UTF8.GetBytes(password);
        byte[] hash = new byte[HashLength];
        generator.GenerateBytes(secret, hash);
        CryptographicOperations.ZeroMemory(secret);
        return hash;
    }

    private static string ComputeLegacy(string password)
    {
        // Version 0.0.4 encoded passwords as ASCII, so other characters became question marks.
        byte[] secret = Encoding.ASCII.GetBytes(password);
        var digest = new Sha256Digest();
        digest.BlockUpdate(secret, 0, secret.Length);
        byte[] hash = new byte[digest.GetDigestSize()];
        digest.DoFinal(hash, 0);
        return Convert.ToHexString(hash);
    }

    private static bool FixedTimeEquals(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(left), Encoding.ASCII.GetBytes(right));

    private static bool TryParse(string stored, out int memory, out int passes, out byte[] salt, out byte[] hash)
    {
        memory = 0;
        passes = 0;
        salt = [];
        hash = [];

        // "", "argon2id", "v=19", "m=7168,t=5,p=1", salt, hash
        string[] parts = stored.Split('$');
        if (parts.Length != 6 || !stored.StartsWith(Argon2Prefix, StringComparison.Ordinal) || parts[2] != "v=19")
        {
            return false;
        }

        string[] costs = parts[3].Split(',');
        if (costs.Length != 3
            || !TryParseCost(costs[0], "m=", MaxMemoryKib, out memory)
            || !TryParseCost(costs[1], "t=", MaxIterations, out passes)
            || costs[2] != "p=1")
        {
            return false;
        }

        try
        {
            salt = Convert.FromBase64String(parts[4]);
            hash = Convert.FromBase64String(parts[5]);
        }
        catch (FormatException)
        {
            return false;
        }

        return salt.Length >= 8 && hash.Length == HashLength;
    }

    private static bool TryParseCost(string text, string name, int maximum, out int value)
    {
        value = 0;
        return text.StartsWith(name, StringComparison.Ordinal)
            && int.TryParse(text[name.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value >= 1
            && value <= maximum;
    }
}
