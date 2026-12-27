using Org.BouncyCastle.Crypto;

namespace TheSailOS.Core.Network.Remote;

/// <summary>The certificate in DER and the key that belongs to it.</summary>
internal sealed record ServerIdentity(byte[] Certificate, AsymmetricKeyParameter Key);
