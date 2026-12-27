namespace TheSailOS.Core.Network.Web;

/// <summary>Something could not be loaded from the web.</summary>
#pragma warning disable CA1032 // The kind is what matters, so there is no constructor without it.
public sealed class WebFailedException(WebFailure failure, string message, Exception? inner = null) : IOException(message, inner)
#pragma warning restore CA1032
{
    public WebFailure Failure { get; } = failure;

    /// <summary>The status of the server, if it was the one to refuse.</summary>
    public int Status { get; init; }
}
