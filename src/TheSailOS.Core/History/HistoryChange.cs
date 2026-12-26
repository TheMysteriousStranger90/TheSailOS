using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.History;

/// <summary>One change with what is needed to take it back.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Subject">The path, the name of the setting, or the name of the snapshot.</param>
public sealed record HistoryChange(ChangeKind Kind, string Subject)
{
    /// <summary>The <see cref="Detail"/> of a directory that was new and empty.</summary>
    internal const string EmptyDirectory = "empty";

    /// <summary>Where it was moved to, the value a setting had, or the checksum of a file that was only added to.</summary>
    public string Detail { get; init; } = "";

    /// <summary>The checksum of the contents before, or nothing if they were not kept.</summary>
    public string Hash { get; init; } = "";

    /// <summary>The size of the file before.</summary>
    public long Size { get; init; }

    /// <summary>Who might read the file then. An old version must not become visible because the file is public now.</summary>
    public Ownership? Ownership { get; init; }

    public SailPath Path => SailPath.Parse(Subject);

    /// <summary>Whether it is about a file or directory.</summary>
    public bool IsAboutFiles => Kind is not (ChangeKind.Setting or ChangeKind.Snapshot);

    /// <summary>Whether the contents before the change cannot be brought back.</summary>
    public bool IsLost => Kind is ChangeKind.Write or ChangeKind.Delete && Hash.Length == 0;
}
