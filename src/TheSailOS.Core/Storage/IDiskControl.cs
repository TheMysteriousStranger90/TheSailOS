namespace TheSailOS.Core.Storage;

/// <summary>The disks of the machine. Call its members while holding <see cref="DiskStore.SyncRoot"/>.</summary>
public interface IDiskControl
{
    /// <summary>Other partitions are mounted for a moment to see what is on them.</summary>
    IReadOnlyList<DiskInfo> GetDisks();

    /// <summary>The size of the system volume.</summary>
    /// <exception cref="IOException">The volume does not report its size.</exception>
    VolumeSpace GetSpace();

    /// <param name="name">The name of a disk.</param>
    /// <returns>Why it cannot be set up, or <see langword="null"/>.</returns>
    string? FindProblem(string name);

    /// <summary>Erases a disk and makes an empty system volume on it. Whoever calls it has asked for the name of the disk again.</summary>
    /// <exception cref="InvalidOperationException">The disk cannot be used.</exception>
    void SetUp(string name);
}
