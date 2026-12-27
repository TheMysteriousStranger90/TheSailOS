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

    /// <summary>
    /// Erases a disk and makes an empty system volume on it. If the disk is large enough and the disc of TheSailOS is there, the
    /// computer starts from the disk afterwards. Whoever calls it has asked for the name of the disk again. It takes a while,
    /// so do not hold the lock.
    /// </summary>
    /// <param name="name">The name of the disk.</param>
    /// <param name="gate">Held while the disks are used, but not all the time.</param>
    /// <param name="report">Told how much is done, in percent.</param>
    /// <returns>Whether the computer can start from it.</returns>
    /// <exception cref="InvalidOperationException">The disk cannot be used.</exception>
    /// <exception cref="IOException">The disk or the disc is damaged.</exception>
    bool SetUp(string name, object gate, Action<int> report);

    /// <summary>Whether the computer starts from the disk of the running system.</summary>
    bool HasBootMenu { get; }

    /// <summary>Chooses the size of the screen for the next start. Only if <see cref="HasBootMenu"/>.</summary>
    /// <param name="width">In pixels, or 0 for what the computer prefers.</param>
    /// <param name="height">In pixels, or 0.</param>
    /// <exception cref="IOException">The disk cannot be written to.</exception>
    void SetBootScreen(int width, int height);

    /// <summary>Puts the system of the disc in the drive onto the disk of the running system. Do not hold the lock.</summary>
    /// <returns>False if it is there already.</returns>
    /// <exception cref="InvalidOperationException">The computer does not start from the disk, or there is no disc.</exception>
    /// <exception cref="IOException">The disk or the disc is damaged. The old system stays.</exception>
    bool UpdateSystem(object gate, Action<int> report);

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
