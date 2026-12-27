using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network.Web;

/// <summary>A file that a user loads from the web, as it is at one moment.</summary>
/// <param name="Id">Its number, a random one with 16 digits.</param>
/// <param name="Address">Where it comes from.</param>
/// <param name="Target">Where it goes when it is complete.</param>
public sealed record Download(string Id, Uri Address, SailPath Target)
{
    public DownloadState State { get; init; }

    /// <summary>How many bytes are here.</summary>
    public long Received { get; init; }

    /// <summary>How many there will be, or <see langword="null"/> if the server does not say it.</summary>
    public long? Total { get; init; }

    /// <summary>Which version of the file the received bytes belong to.</summary>
    public string? Version { get; init; }

    /// <summary>The SHA-256 the file must have, or the one it has when it is complete.</summary>
    public string? Checksum { get; init; }

    /// <summary>Whether somebody said before what the checksum has to be.</summary>
    public bool IsChecked { get; init; }

    /// <summary>Why it has failed.</summary>
    public string? Error { get; init; }

    public int BytesPerSecond { get; init; }

    public bool IsActive => State is DownloadState.Waiting or DownloadState.Running;

    /// <summary>From 0 to 100, or <see langword="null"/> if nobody knows.</summary>
    public int? Percent => State == DownloadState.Done ? 100 : Total is > 0 and { } total ? (int)Math.Min(100, Received * 100 / total) : null;

    public TimeSpan? TimeLeft => State == DownloadState.Running && BytesPerSecond > 0 && Total is { } total
        ? TimeSpan.FromSeconds((total - Received) / (double)BytesPerSecond)
        : null;
}
