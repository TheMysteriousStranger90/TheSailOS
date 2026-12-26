using TheSailOS.Core.Security;

namespace TheSailOS.Core.Storage;

/// <summary>An open stick or disc.</summary>
/// <param name="Path">Where users find it, for example <c>/Media/KINGSTON</c>.</param>
/// <param name="Mount">What the kernel has made of it.</param>
/// <param name="Ownership">Who may do what with everything on it. The volume itself knows nothing of our users.</param>
public sealed record MountedVolume(SailPath Path, VolumeMount Mount, Ownership Ownership)
{
    public string RootDirectory => Mount.RootDirectory;

    public bool IsReadOnly => Mount.IsReadOnly;
}
