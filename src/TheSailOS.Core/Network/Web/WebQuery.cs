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
}
