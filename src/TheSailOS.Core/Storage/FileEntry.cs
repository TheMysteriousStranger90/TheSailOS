using TheSailOS.Core.Security;

namespace TheSailOS.Core.Storage;

/// <summary>A file or directory as shown to a user.</summary>
public sealed record FileEntry(SailPath Path, bool IsDirectory, long Size, Ownership Ownership)
{
    public string Name => Path.Name;

    /// <summary>Names that start with a dot are left out of lists, as in Unix.</summary>
    public bool IsHidden => Name.StartsWith('.');
}
