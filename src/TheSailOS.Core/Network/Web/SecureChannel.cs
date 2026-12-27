using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using Cosmos.Network.Http;

namespace TheSailOS.Core.Network.Web;

/// <summary>
/// TLS 1.2 and 1.3 with the check of certificates from Cosmos.Network.Http. The rest of that package is not used: it
/// refuses headers of more than 4000 characters, which Wikipedia and others send, and keeps connections for too long.
/// Its class for TLS is internal, so an update of the package may break this; <c>WebLoaderTests</c> would notice it.
/// </summary>
internal static class SecureChannel
{
    private const string TypeName = "Cosmos.Network.Http.SslStream, Cosmos.Network.Http";

    /// <summary>Proves that the server has the name and encrypts everything from then on.</summary>
    /// <exception cref="AuthenticationException">The server cannot prove it, or does not answer.</exception>
    public static Stream Open(Socket socket, string server, int timeoutMilliseconds)
    {
        var stream = (NetworkStream)Create(socket);
        try
        {
            stream.ReadTimeout = timeoutMilliseconds;
            stream.WriteTimeout = timeoutMilliseconds;

            // None leaves the choice of the version to it, which means the newest one that both know.
            Authenticate(stream, server, null, null, SslProtocols.None);
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    [return: UnsafeAccessorType(TypeName)]
    private static extern object Create(Socket socket);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "AuthenticateAsClient")]
    private static extern void Authenticate(
        [UnsafeAccessorType(TypeName)] object stream, string targetHost, X509Certificate? clientCertificate, X509Certificate? authority, SslProtocols protocols);
}
