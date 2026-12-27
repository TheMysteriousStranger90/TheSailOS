namespace TheSailOS.Core.Network.Web;

/// <summary>Something a server has asked to be told again.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Value">What the server hears.</param>
/// <param name="Domain">The server, or the domain whose servers all hear it.</param>
public sealed record WebCookie(string Name, string Value, string Domain)
{
    /// <summary>Whether servers below <see cref="Domain"/> hear it too.</summary>
    public bool IsForAllServers { get; init; }

    public string Path { get; init; } = "/";

    /// <summary>When it is over, or <see langword="null"/> when the browser is closed.</summary>
    public DateTimeOffset? Expires { get; init; }

    /// <summary>Whether it is only told over an encrypted connection.</summary>
    public bool IsSecure { get; init; }

    /// <summary>Whether scripts may not see it.</summary>
    public bool IsHidden { get; init; }

    public WebCookieReach Reach { get; init; } = WebCookieReach.Lax;
}
