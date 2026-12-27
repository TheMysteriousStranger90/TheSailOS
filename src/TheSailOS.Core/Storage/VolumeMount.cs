namespace TheSailOS.Core.Storage;

/// <summary>What the kernel has made of a stick or a disc.</summary>
/// <param name="RootDirectory">The directory of the kernel its files are in.</param>
/// <param name="IsReadOnly">Whether nobody can write to it.</param>
/// <param name="IsLink">
/// Tells of a name in a directory of the kernel whether it is a symbolic link. The kernel follows them, also to other disks,
/// and whoever has made the disc could let one lead to the files of the system.
/// </param>
public sealed record VolumeMount(string RootDirectory, bool IsReadOnly, Func<string, string, bool> IsLink);
