namespace TheSailOS.Core.Storage;

/// <summary>The disks of the machine. It only looks at them.</summary>
public interface IDiskControl
{
    /// <summary>Call it while holding <see cref="DiskStore.SyncRoot"/>: other partitions are mounted for a moment.</summary>
    IReadOnlyList<DiskInfo> GetDisks();

    /// <summary>The size of the system volume. Call it while holding <see cref="DiskStore.SyncRoot"/>.</summary>
    /// <exception cref="IOException">The volume does not report its size.</exception>
    VolumeSpace GetSpace();
}
