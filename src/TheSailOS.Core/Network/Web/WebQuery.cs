namespace TheSailOS.Core.Network.Web;

/// <summary>What is asked from a server.</summary>
/// <param name="Address">Where it is.</param>
public sealed record WebQuery(Uri Address)
{
    /// <summary>The first byte wanted, to go on with a download.</summary>
    public int Start { get; init; }

    /// <summary>Which version of the file the bytes before belong to. The server sends all of it if it has another one.</summary>
    public string? Version { get; init; }

    /// <summary>What kinds of contents are welcome.</summary>
    public string Accept { get; init; } = "*/*";

    /// <summary>The languages of the reader, or <see langword="null"/>.</summary>
    public string? Languages { get; init; }

    /// <summary>Whether the server may pack the contents. Not for files, whose size and checksum should be the real ones.</summary>
    public bool MayBePacked { get; init; }

    /// <summary>Whether a secure server may send the reader on to one that is not.</summary>
    public bool MayBecomeInsecure { get; init; }

    /// <summary>What is sent to the server, or <see langword="null"/> to only ask for something.</summary>
    public byte[]? Body { get; init; }

    /// <summary>What <see cref="Body"/> is.</summary>
    public string BodyType { get; init; } = "application/x-www-form-urlencoded";

    /// <summary>Another word than GET or POST, or <see langword="null"/>.</summary>
    public string? Method { get; init; }

    /// <summary>More lines for the server, from a script.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; init; } = [];

    /// <summary>The cookies of the user, or <see langword="null"/> to send and take none.</summary>
    public CookieJar? Cookies { get; init; }

    /// <summary>The page it is asked from, or <see langword="null"/> if somebody has typed the address.</summary>
    public Uri? Site { get; init; }

    /// <summary>Whether a page is wanted that will be shown, and not a part of one.</summary>
    public bool IsPage { get; init; }

    /// <summary>Whether to refuse servers in the local network. Pages from the internet have no business with the router.</summary>
    public bool RefusesLocal { get; init; }

    /// <summary>Whether to say which page asks, so that the server can decide whether that page may read the answer.</summary>
    public bool TellsOrigin { get; init; }

    /// <summary>Whether to refuse being led to another server.</summary>
    public bool StaysOnServer { get; init; }

    /// <summary>Whether an answer that says "error" is wanted too. Without that it becomes an exception.</summary>
    public bool TakesErrors { get; init; }
}
