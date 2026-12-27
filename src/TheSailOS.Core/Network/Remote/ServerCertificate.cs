using System.Net;
using System.Text;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// The certificate this machine shows to others. It has signed it itself, so a browser asks the first time; the
/// fingerprint in the settings tells whether it is really this machine.
/// The key is in <c>/System</c>, which only administrators may read.
/// </summary>
public sealed class ServerCertificate(DiskStore store, TimeProvider clock)
{
    private const int ValidYears = 5;
    private static readonly SailPath s_path = SailPath.Parse("/System/server.pem");

    private readonly Lock _lock = new();
    private ServerIdentity? _identity;

    /// <summary>The SHA-256 of the certificate as browsers show it, or <see langword="null"/> while there is none.</summary>
    public string? Fingerprint { get; private set; }

    /// <summary>Reads the certificate, or makes one if there is none that is still valid. Takes a moment.</summary>
    internal ServerIdentity Get()
    {
        lock (_lock)
        {
            return _identity ??= Load() ?? Create();
        }
    }

    private ServerIdentity? Load()
    {
        if (!store.FileExists(s_path))
        {
            return null;
        }

        try
        {
            string text = Encoding.ASCII.GetString(store.ReadAllBytes(s_path));
            using var reader = new StringReader(text);
            using var pem = new PemReader(reader);
            if (pem.ReadObject() is Org.BouncyCastle.X509.X509Certificate found
                && pem.ReadObject() is AsymmetricCipherKeyPair keys
                && found.NotAfter > clock.GetUtcNow().UtcDateTime.AddDays(1))
            {
                return Use(found, keys);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or GeneralSecurityException or ArgumentException or PemException)
        {
            // A damaged one is replaced. Browsers will ask again, and that is right.
        }

        return null;
    }

    private ServerIdentity Create()
    {
        var random = new SecureRandom();
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(SecObjectIdentifiers.SecP256r1, random));
        AsymmetricCipherKeyPair keys = generator.GenerateKeyPair();

        // A clock that is a little behind on the other side must not make it invalid.
        DateTime now = clock.GetUtcNow().UtcDateTime;
        var name = new X509Name($"CN={ProductInfo.Name}");
        var builder = new X509V3CertificateGenerator();
        builder.SetSerialNumber(new BigInteger(120, random).Add(BigInteger.One));
        builder.SetIssuerDN(name);
        builder.SetSubjectDN(name);
        builder.SetNotBefore(now.AddDays(-2));
        builder.SetNotAfter(now.AddYears(ValidYears));
        builder.SetPublicKey(keys.Public);
        builder.AddExtension(X509Extensions.BasicConstraints, critical: true, new BasicConstraints(cA: false));
        builder.AddExtension(X509Extensions.ExtendedKeyUsage, critical: false, new ExtendedKeyUsage(KeyPurposeID.id_kp_serverAuth));
        builder.AddExtension(X509Extensions.SubjectAlternativeName, critical: false, new GeneralNames(new GeneralName(GeneralName.DnsName, "thesailos.local")));
        Org.BouncyCastle.X509.X509Certificate certificate = builder.Generate(new Asn1SignatureFactory("SHA256withECDSA", keys.Private, random));

        using var text = new StringWriter { NewLine = "\n" };
        using (var writer = new PemWriter(text))
        {
            writer.WriteObject(certificate);
            writer.WriteObject(keys);
        }

        store.WriteAllBytes(s_path, Encoding.ASCII.GetBytes(text.ToString()));
        return Use(certificate, keys);
    }

    private ServerIdentity Use(Org.BouncyCastle.X509.X509Certificate certificate, AsymmetricCipherKeyPair keys)
    {
        byte[] bytes = certificate.GetEncoded();
        Fingerprint = string.Join(':', Sha256.Compute(bytes).Select(static value => value.ToString("X2", global::System.Globalization.CultureInfo.InvariantCulture)));
        return new ServerIdentity(bytes, keys.Private);
    }
}
