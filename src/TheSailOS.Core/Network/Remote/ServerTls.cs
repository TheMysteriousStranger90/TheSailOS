using Org.BouncyCastle.Security;
using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;

namespace TheSailOS.Core.Network.Remote;

/// <summary>What this machine wants as a server: TLS 1.2 or 1.3 with elliptic curves, and its own certificate.</summary>
internal sealed class ServerTls(ServerIdentity identity) : DefaultTlsServer(new BcTlsCrypto(new SecureRandom()))
{
    // ChaCha20 first: the kernel does not use the instructions of the processor for AES.
    private static readonly int[] s_ciphers =
    [
        CipherSuite.TLS_CHACHA20_POLY1305_SHA256, CipherSuite.TLS_AES_128_GCM_SHA256, CipherSuite.TLS_AES_256_GCM_SHA384,
        CipherSuite.TLS_ECDHE_ECDSA_WITH_CHACHA20_POLY1305_SHA256, CipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256,
        CipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384,
    ];

    private static readonly int[] s_groups = [NamedGroup.x25519, NamedGroup.secp256r1, NamedGroup.secp384r1];

    public override int[] GetSupportedGroups() => s_groups;

    public override TlsCredentials GetCredentials()
    {
        // The only one that fits the key, whose curve is P-256.
        SignatureAndHashAlgorithm? algorithm = m_context.SecurityParameters.ClientSigAlgs?.FirstOrDefault(
            static offered => offered is { Signature: SignatureAlgorithm.ecdsa, Hash: HashAlgorithm.sha256 });
        if (algorithm is null)
        {
            throw new TlsFatalAlert(AlertDescription.handshake_failure);
        }

        TlsCertificate certificate = Crypto.CreateCertificate(identity.Certificate);
        Certificate chain = TlsUtilities.IsTlsV13(m_context)
            ? new Certificate(TlsUtilities.EmptyBytes, [new CertificateEntry(certificate, null)])
            : new Certificate([certificate]);
        return new BcDefaultTlsCredentialedSigner(new TlsCryptoParameters(m_context), (BcTlsCrypto)Crypto, identity.Key, chain, algorithm);
    }

    protected override int[] GetSupportedCipherSuites() => s_ciphers;
}
