using System.Globalization;
using System.IO.Compression;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;

namespace TheSailOS.Core.Network.Web;

/// <summary>
/// Asks servers over HTTP and HTTPS. A secure server has to prove its name with a certificate that leads to one of the
/// roots of Mozilla; there is no way around it. Nothing is sent that could recognize the user: no cookies, no address of the page before.
/// </summary>
public static class WebLoader
{
    private const int MaximumForwards = 8;
    private const int TimeoutMilliseconds = 20_000;

    private static string Agent { get; } = $"{ProductInfo.Name}/{ProductInfo.Version}";

    /// <summary>Takes a while; not for a thread that draws.</summary>
    /// <exception cref="WebFailedException">There is no answer, or it is an error.</exception>
    public static WebAnswer Open(WebQuery query, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        Uri address = WebAddress.WithoutFragment(query.Address);
        for (int i = 0; i <= MaximumForwards; i++)
        {
            if (!WebAddress.IsWeb(address))
            {
                throw new WebFailedException(WebFailure.InvalidAddress, "This address cannot be loaded");
            }

            cancellation.ThrowIfCancellationRequested();
            WebAnswer answer = Send(query, address);
            int status = answer.Status;
            if (status is 301 or 302 or 303 or 307 or 308 && answer.GetHeader("Location") is { Length: > 0 } location)
            {
                answer.Dispose();
                if (!WebAddress.TryResolve(address, location, out Uri? next))
                {
                    throw new WebFailedException(WebFailure.InvalidAddress, $"{address.Host} leads to an address that cannot be loaded");
                }

                if (WebAddress.IsSecure(address) && !WebAddress.IsSecure(next) && !query.MayBecomeInsecure)
                {
                    throw new WebFailedException(WebFailure.NotTrusted, $"{address.Host} leads to an address without encryption");
                }

                address = WebAddress.WithoutFragment(next);
                continue;
            }

            if (status is < 200 or >= 300)
            {
                answer.Dispose();
                throw new WebFailedException(WebFailure.Refused, $"{address.Host} answered with the error {status}") { Status = status };
            }

            return answer;
        }

        throw new WebFailedException(WebFailure.Broken, $"{query.Address.Host} forwards again and again");
    }

    internal static WebFailedException Translate(Exception exception, Uri address)
    {
        if (exception is WebFailedException known)
        {
            return known;
        }

        for (Exception? inner = exception; inner is not null; inner = inner.InnerException)
        {
            switch (inner)
            {
                case SocketException { SocketErrorCode: SocketError.TimedOut }:
                    return new WebFailedException(WebFailure.TimedOut, $"{address.Host} does not answer", exception);
                case SocketException:
                    return new WebFailedException(WebFailure.NoConnection, $"There is no connection to {address.Host}", exception);

                // The package says so for everything that goes wrong before the connection is secure.
                case AuthenticationException when Innermost(inner).Contains("certificate", StringComparison.OrdinalIgnoreCase):
                    return new WebFailedException(WebFailure.NotTrusted, $"{address.Host} is not trusted: {Innermost(inner)}", exception);
                case AuthenticationException:
                    return new WebFailedException(WebFailure.NoConnection, $"There is no secure connection to {address.Host}: {Innermost(inner)}", exception);
            }
        }

        return new WebFailedException(WebFailure.Broken, $"The answer of {address.Host} was cut off", exception);
    }

    private static string Innermost(Exception exception)
    {
        while (exception.InnerException is { } inner)
        {
            exception = inner;
        }

        return RemoteName(exception.Message);
    }

    /// <summary>Words of a server on one line, without anything that could move the cursor.</summary>
    private static string RemoteName(string text) =>
        string.Concat(text.Select(static character => char.IsControl(character) ? ' ' : character).Take(200)).Trim();

    private static WebAnswer Send(WebQuery query, Uri address)
    {
        for (bool mayBeUsed = true; ; mayBeUsed = false)
        {
            WebConnection connection = Connect(address, mayBeUsed);
            bool wasUsed = connection.IsUsed;
            try
            {
                connection.Send(CreateQuestion(query, address));
                WebHead head = connection.ReadHead();
                var body = new WebBody(connection, head);
                return new WebAnswer(address, head, body.Announced, Unpack(body, head["Content-Encoding"]));
            }
#pragma warning disable CA1031 // The sockets of Cosmos throw exceptions of any kind.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                connection.Dispose();

                // A connection that was kept may have been closed by the server just now. Then a new one is tried.
                if (!wasUsed)
                {
                    throw Translate(exception, address);
                }
            }
        }
    }

    private static WebConnection Connect(Uri address, bool mayBeUsed)
    {
        try
        {
            return WebConnection.Open(address, mayBeUsed, TimeoutMilliseconds);
        }
#pragma warning disable CA1031 // The sockets of Cosmos throw exceptions of any kind.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            WebFailedException failure = exception is IOException { InnerException: null } and not WebFailedException
                ? new WebFailedException(WebFailure.UnknownServer, exception.Message, exception)
                : Translate(exception, address);
            throw failure.Failure == WebFailure.Broken ? new WebFailedException(WebFailure.NoConnection, $"There is no connection to {address.Host}", exception) : failure;
        }
    }

    private static string CreateQuestion(WebQuery query, Uri address)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"GET {address.PathAndQuery} HTTP/1.1\r\n");
        text.Append(CultureInfo.InvariantCulture, $"Host: {address.IdnHost}{(address.IsDefaultPort ? "" : ":" + address.Port.ToString(CultureInfo.InvariantCulture))}\r\n");
        Add("User-Agent", Agent);
        Add("Accept", query.Accept);
        Add("Accept-Language", query.Languages);
        Add("Accept-Encoding", query.MayBePacked ? "gzip, deflate" : "identity");
        if (query.Start > 0)
        {
            Add("Range", string.Create(CultureInfo.InvariantCulture, $"bytes={query.Start}-"));
            Add("If-Range", query.Version);
        }

        // The next picture of a page comes over the same connection, without another handshake.
        Add("Connection", "keep-alive");
        return text.Append("\r\n").ToString();

        // A version comes from a server. It must not be able to add lines of its own.
        void Add(string name, string? value)
        {
            if (value is not null && !value.Any(char.IsControl))
            {
                text.Append(name).Append(": ").Append(value).Append("\r\n");
            }
        }
    }

    private static Stream Unpack(Stream body, string encoding) => encoding.Trim().ToUpperInvariant() switch
    {
        "GZIP" or "X-GZIP" => new GZipStream(body, CompressionMode.Decompress),
        "DEFLATE" => new ZLibStream(body, CompressionMode.Decompress),
        _ => body,
    };
}
