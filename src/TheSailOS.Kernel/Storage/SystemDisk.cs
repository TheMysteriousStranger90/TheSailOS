using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.FileSystem.Ext2;
using Cosmos.Kernel.System.FileSystem.Fat;
using Cosmos.Kernel.System.FileSystem.Iso9660;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core;
using TheSailOS.Core.Storage;
using TheSailOS.Kernel.Hardware;

namespace TheSailOS.Kernel.Storage;

/// <summary>
/// Finds the volume of TheSailOS and mounts it. Other volumes are only looked at, mounted read-only.
/// Without a usable volume the system runs live from memory; a disk is never formatted by itself.
/// </summary>
internal static class SystemDisk
{
    private const string MountPoint = "/mnt";
    private const string ProbePoint = "/probe";
    public const string DiskDriver = "fat";
    private const string MemoryDriver = "ramfat";
    private const int MemoryDiskSectors = 32 * 1024; // 16 MiB

    /// <summary>The first sector of a new partition; 1 MiB is what other systems use too.</summary>
    private const ulong FirstPartitionSector = 2048;
    private const ulong MinimumDiskBytes = 64 * 1024 * 1024;
    public const byte Fat32SystemId = 0x0C;

    /// <summary>A GPT keeps this many sectors at both ends of a disk.</summary>
    private const ulong GptSectors = 34;

    /// <summary>The mounted partition, or <see langword="null"/> for a live system.</summary>
    public static Partition? Current { get; private set; }

    /// <param name="error">Where problems are reported.</param>
    /// <param name="createRuntime">Opens the rest of the system. A damaged file it finds counts like one found here.</param>
    public static SystemRuntime Open(TextWriter error, Func<SailSystem, SystemRuntime> createRuntime)
    {
        VfsManager.RegisterFileSystem(DiskDriver, new FatFileSystemType());
        VfsManager.RegisterFileSystem(MediaDrives.DiscDriver, new Iso9660FileSystemType());
        VfsManager.RegisterFileSystem(MediaDrives.LinuxDriver, new Ext2FileSystemType());

        foreach (Partition partition in StorageManager.Partitions)
        {
            if (!IsSystemVolume(partition)
                || !VfsManager.TryMount(DiskDriver, partition, MountFlags.None, MountPoint, out _))
            {
                continue;
            }

            try
            {
                SystemRuntime runtime = createRuntime(SailSystem.Open(MountPoint, HardwareClock.Instance));
                Current = partition;
                return runtime;
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // Never go on with half a system: without its user database anyone could become an administrator.
                VfsManager.TryUnmount(MountPoint);
                error.WriteLine($"The system on {partition.Name} cannot be used: {exception.Message}");
                error.WriteLine("Its files were left as they are.");
            }
        }

        return createRuntime(OpenLive());
    }

    public static VolumeSpace GetSpace() =>
        VfsManager.TryStatFs(MountPoint, out VfsStatFs stats)
            ? new VolumeSpace(Current?.Name, stats.Blocks * stats.BlockSize, stats.AvailableBlocks * stats.BlockSize)
            : throw new IOException("The volume does not report its size.");

    /// <summary>Waits for a background job that is just writing, and leaves the disk complete before the power goes off.</summary>
    public static void Close(SailSystem system)
    {
        lock (system.Store.SyncRoot)
        {
            foreach (MountedVolume volume in system.Store.Volumes.Volumes)
            {
                VfsManager.TryUnmount(volume.RootDirectory);
            }

            VfsManager.TryUnmount(MountPoint);
        }
    }

    public static bool IsSystemVolume(Partition partition)
    {
        try
        {
            if (ReferenceEquals(partition, Current))
            {
                return true;
            }

            if (!VfsManager.TryMount(DiskDriver, partition, MountFlags.ReadOnly, ProbePoint, out _))
            {
                return false;
            }

            try
            {
                return SailSystem.IsSystemVolume(ProbePoint);
            }
            finally
            {
                VfsManager.TryUnmount(ProbePoint);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            // A disk that cannot be read is not the system disk.
            return false;
        }
    }

    /// <returns>Who uses the disk now, or <see langword="null"/>.</returns>
    public static string? FindUse(IBlockDevice disk) =>
        ReferenceEquals(disk, Current?.Host) ? "the running system is on it"
        : VfsManager.Mounts.Any(mount => ReferenceEquals(mount.Partition?.Host, disk)) ? "it is open; 'eject' closes it"
        : null;

    /// <returns>Why the disk cannot be set up, or <see langword="null"/>.</returns>
    public static string? FindProblem(IBlockDevice disk) =>
        disk is IRemovableMedia { IsReadOnly: true } ? "it is read-only"
        : FindUse(disk) is { } use ? use
        : disk.BlockCount * disk.BlockSize < MinimumDiskBytes ? "it is smaller than 64 MiB"
        : disk.BlockCount > uint.MaxValue ? "it is too large for an MBR partition table"
        : null;

    /// <summary>Erases the disk and makes one empty system volume on it. The next start uses it.</summary>
    public static void SetUp(IBlockDevice disk)
    {
        if (FindProblem(disk) is { } problem)
        {
            throw new InvalidOperationException($"{disk.Name} cannot be used: {problem}.");
        }

        Partition partition = MakePartition(disk, Fat32SystemId);
        var options = new FatFormatOptions { Type = FatType.Fat32, VolumeLabel = "THESAILOS  " };
        if (!VfsManager.TryFormat(DiskDriver, partition, options)
            || !VfsManager.TryMount(DiskDriver, partition, MountFlags.None, ProbePoint, out _))
        {
            throw new IOException($"{disk.Name} could not be formatted.");
        }

        try
        {
            SailSystem.Open(ProbePoint, HardwareClock.Instance);
        }
        finally
        {
            VfsManager.TryUnmount(ProbePoint);
        }
    }

    /// <summary>Erases the partitions of a disk and makes one on all of it.</summary>
    /// <param name="disk">The disk.</param>
    /// <param name="systemId">What will be on it, for other systems.</param>
    public static Partition MakePartition(IBlockDevice disk, byte systemId)
    {
        // An old GPT would win over the new MBR. An MBR is used because the GPT of Cosmos has no checksums
        // and no backup, so other systems reject it.
        byte[] empty = new byte[disk.BlockSize];
        for (ulong sector = 0; sector < GptSectors; sector++)
        {
            disk.WriteBlock(sector, 1, empty);
            disk.WriteBlock(disk.BlockCount - 1 - sector, 1, empty);
        }

        Mbr.Create(disk);
        bool isPartitioned = PartitionManager.Create(
            disk, FirstPartitionSector, disk.BlockCount - FirstPartitionSector, systemId, Gpt.BasicDataPartitionType);
        StorageManager.RescanPartitions(disk);
        return isPartitioned && StorageManager.GetPartitions(disk) is [var partition]
            ? partition
            : throw new IOException($"{disk.Name} could not be partitioned.");
    }

    private static SailSystem OpenLive()
    {
        VfsManager.RegisterFileSystem(MemoryDriver, new FatFileSystemType(new MemoryBlockDevice("ram0", MemoryDiskSectors)));
        if (!VfsManager.TryFormat(MemoryDriver, "", new FatFormatOptions { Type = FatType.Fat16 })
            || !VfsManager.TryMount(MemoryDriver, "", MountFlags.None, MountPoint, out _))
        {
            throw new IOException("The memory disk could not be created.");
        }

        return SailSystem.Open(MountPoint, HardwareClock.Instance, isLive: true);
    }
}
