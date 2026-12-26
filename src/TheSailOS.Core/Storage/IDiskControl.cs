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

    /// <param name="name">The name of a disk.</param>
    /// <returns>Why it cannot be formatted as a stick, or <see langword="null"/>.</returns>
    string? FindFormatProblem(string name);

    /// <summary>Erases a stick and makes one empty volume on it. It takes a while and needs no lock, because nobody uses the stick.</summary>
    /// <exception cref="IOException">It was taken out, or cannot be written to.</exception>
    void Format(string name, MediaFormat format, string label);

    /// <summary>The volumes on sticks and discs. It reads nothing from them and needs no lock.</summary>
    IReadOnlyList<MediaInfo> GetMedia();

    /// <summary>Reads sectors of a stick or a disc, to see what it is.</summary>
    /// <exception cref="IOException">It cannot be read.</exception>
    byte[] Read(MediaInfo media, ulong sector, int count);

    /// <summary>Makes the files of a stick or a disc accessible.</summary>
    /// <exception cref="IOException">It is gone or damaged.</exception>
    VolumeMount Mount(MediaInfo media, MediaFormat format);

    /// <summary>Writes what is left and lets go of a stick or a disc.</summary>
    /// <param name="rootDirectory">What <see cref="Mount"/> has given.</param>
    void Unmount(string rootDirectory);
}
