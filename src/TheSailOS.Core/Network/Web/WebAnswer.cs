namespace TheSailOS.Core.Network.Web;

/// <summary>The answer of a server, whose contents are read while they arrive.</summary>
public sealed class WebAnswer : IDisposable
{
    private readonly WebHead _head;
    private readonly Stream _body;

    /// <param name="address">Where it comes from.</param>
    /// <param name="head">What stands before the contents.</param>
    /// <param name="length">How much was announced.</param>
    /// <param name="body">The contents, unpacked.</param>
    internal WebAnswer(Uri address, WebHead head, long? length, Stream body)
    {
        Address = address;
        Length = length;
        _head = head;
        _body = body;
    }

    /// <summary>Where the contents really came from, after all forwarding.</summary>
    public Uri Address { get; }

    public int Status => _head.Status;

    /// <summary>The words behind the number, such as <c>Not Found</c>. Often empty.</summary>
    public string Reason => _head.Reason;

    /// <summary>Whether the server is in the local network.</summary>
    public bool IsLocal { get; internal init; }

    /// <summary>Such as <c>text/html; charset=utf-8</c>, or empty.</summary>
    public string ContentType => GetHeader("Content-Type");

    /// <summary>How much will come, or <see langword="null"/> if the server does not say it. Packed contents count as they are sent.</summary>
    public long? Length { get; }

    /// <summary>What changes when the file does, for <see cref="WebQuery.Version"/>.</summary>
    public string? Version =>
        GetHeader("ETag") is { Length: > 0 } tag && !tag.StartsWith("W/", StringComparison.Ordinal) ? tag
        : GetHeader("Last-Modified") is { Length: > 0 } date ? date
        : null;

    /// <summary>Whether the contents begin at the place that was asked for.</summary>
    public bool StartsAt(int position) =>
        Status == 206 && GetHeader("Content-Range").StartsWith(string.Create(global::System.Globalization.CultureInfo.InvariantCulture, $"bytes {position}-"), StringComparison.OrdinalIgnoreCase);

    public string GetHeader(string name) => _head[name];

    /// <summary>All lines before the contents, but for cookies: no script may see those.</summary>
    public IReadOnlyDictionary<string, string> Headers => _head.Headers;

    /// <returns>0 at the end.</returns>
    /// <exception cref="WebFailedException">The connection broke before the end.</exception>
    public int Read(byte[] buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        try
        {
            return _body.Read(buffer, 0, buffer.Length);
        }
#pragma warning disable CA1031 // The sockets of Cosmos throw exceptions of any kind.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            throw WebLoader.Translate(exception, Address);
        }
    }

    /// <summary>Reads everything into memory.</summary>
    /// <param name="maximumLength">More is refused.</param>
    /// <param name="cancellation">Ends the loading between two pieces.</param>
    public byte[] ReadAll(int maximumLength, CancellationToken cancellation = default)
    {
        using var result = new MemoryStream();
        byte[] buffer = new byte[16 * 1024];
        while (Read(buffer) is var count and > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            if (result.Length + count > maximumLength)
            {
                throw new WebFailedException(WebFailure.TooLarge, $"{Address.Host} sends more than {maximumLength / (1024 * 1024)} MiB");
            }

            result.Write(buffer, 0, count);
        }

        return result.ToArray();
    }

    public void Dispose() => _body.Dispose();
}
