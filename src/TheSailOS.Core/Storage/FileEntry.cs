using TheSailOS.Core.Security;

namespace TheSailOS.Core.Storage;

/// <summary>A file or directory as shown to a user.</summary>
public sealed record FileEntry(SailPath Path, bool IsDirectory, long Size, Ownership Ownership)
{
    public string Name => Path.Name;
}
