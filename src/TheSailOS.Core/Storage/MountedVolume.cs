using TheSailOS.Core.Security;

namespace TheSailOS.Core.Storage;

/// <summary>An open stick or disc.</summary>
/// <param name="Path">Where users find it, for example <c>/Media/KINGSTON</c>.</param>
/// <param name="RootDirectory">Where the kernel has mounted it.</param>
/// <param name="IsReadOnly">Whether nobody can write to it.</param>
/// <param name="Ownership">Who may do what with everything on it. The volume itself knows nothing of our users.</param>
public sealed record MountedVolume(SailPath Path, string RootDirectory, bool IsReadOnly, Ownership Ownership);
