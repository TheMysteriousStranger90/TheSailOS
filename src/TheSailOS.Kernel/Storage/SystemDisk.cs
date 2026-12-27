using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.FileSystem.Ext2;
using Cosmos.Kernel.System.FileSystem.Fat;
using Cosmos.Kernel.System.FileSystem.Iso9660;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Storage.Boot;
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
    private const string BootPoint = "/bootdisk";
    public const string DiskDriver = "fat";
    private const string MemoryDriver = "ramfat";
    private const int MemoryDiskSectors = 32 * 1024; // 16 MiB

    /// <summary>The first sector of a new partition; 1 MiB is what other systems use too.</summary>
    private const ulong FirstPartitionSector = 2048;
    private const ulong MinimumDiskBytes = 64 * 1024 * 1024;
    public const byte Fat32SystemId = 0x0C;

    /// <summary>The mark of the partition UEFI starts from.</summary>
    private const byte EfiSystemId = 0xEF;

    /// <summary>
    /// Room for two kernels, and enough for FAT32 with clusters of a usual size, which is the only kind each firmware reads.
    /// </summary>
    private const ulong BootPartitionBytes = 288 * 1024 * 1024;

    /// <summary>A smaller disk only keeps the files; the computer goes on starting from the disc.</summary>
    private const ulong MinimumBootDiskBytes = 512 * 1024 * 1024;

    /// <summary>A GPT keeps this many sectors at both ends of a disk.</summary>
    private const ulong GptSectors = 34;

    /// <summary>The mounted partition, or <see langword="null"/> for a live system.</summary>
    public static Partition? Current { get; private set; }

    /// <summary>The partition the computer starts from, on the disk of the running system.</summary>
    private static Partition? s_boot;

    /// <summary>Whether the computer can start from the disk of the running system.</summary>
    public static bool HasBootMenu => s_boot is not null;

    /// <param name="error">Where problems are reported.</param>
    /// <param name="createRuntime">Opens the rest of the system. A damaged file it finds counts like one found here.</param>
    public static SystemRuntime Open(TextWriter error, Func<SailSystem, SystemRuntime> createRuntime)
    {
        VfsManager.RegisterFileSystem(DiskDriver, new FatFileSystemType());
        VfsManager.RegisterFileSystem(MediaDrives.DiscDriver, new Iso9660FileSystemType());
        VfsManager.RegisterFileSystem(MediaDrives.LinuxDriver, new Ext2FileSystemType());
        BootMedium.Register();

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
                s_boot = StorageManager.GetPartitions(partition.Host).FirstOrDefault(static other => FindContents(other) == PartitionUse.Boot);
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

    private static bool IsSystemVolume(Partition partition) => FindContents(partition) == PartitionUse.AnotherSystem;

    /// <summary>Looks what is on a partition that is not in use.</summary>
    public static PartitionUse FindContents(Partition partition)
    {
        try
        {
            if (ReferenceEquals(partition, Current)
                || !VfsManager.TryMount(DiskDriver, partition, MountFlags.ReadOnly, ProbePoint, out _))
            {
                return PartitionUse.Other;
            }

            try
            {
                return SailSystem.IsSystemVolume(ProbePoint) ? PartitionUse.AnotherSystem
                    : BootFiles.AreInstalled(ProbePoint) ? PartitionUse.Boot
                    : PartitionUse.Other;
            }
            finally
            {
                VfsManager.TryUnmount(ProbePoint);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            // A disk that cannot be read is not the system disk.
            return PartitionUse.Other;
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
        : BootMedium.Is(disk) ? "it holds the TheSailOS that this computer has started from"
        : null;

    /// <summary>
    /// Erases the disk and makes an empty system volume on it, which the next start uses. With the disc of TheSailOS at hand it
    /// also makes a volume from which the computer starts, with a BIOS and with UEFI.
    /// </summary>
    /// <param name="disk">The disk.</param>
    /// <param name="gate">Held while the disks are used, but not all the time.</param>
    /// <param name="report">Told how much is done, in percent.</param>
    /// <returns>Whether the computer can start from it.</returns>
    public static bool SetUp(IBlockDevice disk, object gate, Action<int> report)
    {
        BootMedium? medium = null;
        try
        {
            Partition? boot = null;
            lock (gate)
            {
                if (FindProblem(disk) is { } problem)
                {
                    throw new InvalidOperationException($"{disk.Name} cannot be used: {problem}.");
                }

                medium = disk.BlockCount * disk.BlockSize >= MinimumBootDiskBytes && disk.BlockSize == BootSector.SectorSize ? BootMedium.Open() : null;
                Partition system;
                if (medium is null)
                {
                    system = MakePartition(disk, Fat32SystemId);
                }
                else
                {
                    ulong bootSectors = BootPartitionBytes / disk.BlockSize;
                    Partition[] both = MakePartitions(disk, (EfiSystemId, bootSectors), (Fat32SystemId, disk.BlockCount - FirstPartitionSector - bootSectors));
                    (boot, system) = (both[0], both[1]);
                    Format(boot, "SAILBOOT   ");
                }

                Format(system, "THESAILOS  ");
                Mount(system, ProbePoint);
                try
                {
                    SailSystem.Open(ProbePoint, HardwareClock.Instance);
                }
                finally
                {
                    VfsManager.TryUnmount(ProbePoint);
                }

                if (boot is not null)
                {
                    Mount(boot, BootPoint);
                }
            }

            if (boot is null || medium is null)
            {
                return false;
            }

            try
            {
                BootFiles.Install(BootMedium.Root, BootPoint, gate, report);
            }
            finally
            {
                lock (gate)
                {
                    VfsManager.TryUnmount(BootPoint);
                }
            }

            lock (gate)
            {
                // Last of all: a disk that is not complete must not look as if a computer could start from it.
                WriteLoader(disk, medium.Loader);
            }

            return true;
        }
        finally
        {
            lock (gate)
            {
                medium?.Dispose();
            }
        }
    }

    public static void SetBootScreen(int width, int height)
    {
        Mount(s_boot ?? throw new InvalidOperationException("The computer does not start from this disk."), BootPoint);
        try
        {
            BootMenu menu = BootFiles.ReadMenu(BootPoint) ?? throw new IOException("The menu of the boot loader is damaged.");
            BootFiles.WriteMenu(BootPoint, menu with { Width = width, Height = height });
        }
        finally
        {
            VfsManager.TryUnmount(BootPoint);
        }
    }

    /// <summary>Puts the system of the disc onto the disk, beside the one that is there.</summary>
    /// <returns>False if it is the same one.</returns>
    public static bool Update(object gate, Action<int> report)
    {
        Partition boot = s_boot ?? throw new InvalidOperationException("The computer does not start from the disk of this system.");
        BootMedium medium;
        lock (gate)
        {
            medium = BootMedium.Open() ?? throw new InvalidOperationException("There is no disc or stick with TheSailOS.");
            try
            {
                Mount(boot, BootPoint);
            }
            catch (IOException)
            {
                medium.Dispose();
                throw;
            }
        }

        try
        {
            return BootFiles.Update(BootMedium.Root, BootPoint, gate, report);
        }
        finally
        {
            lock (gate)
            {
                VfsManager.TryUnmount(BootPoint);
                medium.Dispose();
            }
        }
    }

    private static void Format(Partition partition, string label)
    {
        if (!VfsManager.TryFormat(DiskDriver, partition, new FatFormatOptions { Type = FatType.Fat32, VolumeLabel = label }))
        {
            throw new IOException($"{partition.Name} could not be formatted.");
        }
    }

    private static void Mount(Partition partition, string place)
    {
        if (!VfsManager.TryMount(DiskDriver, partition, MountFlags.None, place, out _))
        {
            throw new IOException($"{partition.Name} cannot be read.");
        }
    }

    private static void WriteLoader(IBlockDevice disk, byte[] loader)
    {
        const int ActiveMark = 446;

        byte[] first = new byte[BootSector.SectorSize];
        disk.ReadBlock(0, 1, first);

        // Some computers start only from a disk with an active partition.
        first[ActiveMark] = 0x80;
        byte[] sectors = BootSector.Join(loader, first);
        disk.WriteBlock(1, BootSector.Count - 1, sectors.AsSpan(BootSector.SectorSize));
        disk.WriteBlock(0, 1, sectors.AsSpan(0, BootSector.SectorSize));
        disk.Flush();
    }

    /// <summary>Erases the partitions of a disk and makes one on all of it.</summary>
    /// <param name="disk">The disk.</param>
    /// <param name="systemId">What will be on it, for other systems.</param>
    public static Partition MakePartition(IBlockDevice disk, byte systemId) =>
        MakePartitions(disk, (systemId, disk.BlockCount - FirstPartitionSector))[0];

    /// <summary>Erases the partitions of a disk and makes new ones, one behind the other.</summary>
    private static Partition[] MakePartitions(IBlockDevice disk, params (byte SystemId, ulong Sectors)[] sizes)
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
        ulong start = FirstPartitionSector;
        bool isPartitioned = true;
        foreach ((byte systemId, ulong sectors) in sizes)
        {
            isPartitioned &= PartitionManager.Create(disk, start, sectors, systemId, Gpt.BasicDataPartitionType);
            start += sectors;
        }

        StorageManager.RescanPartitions(disk);
        Partition[] partitions = [.. StorageManager.GetPartitions(disk).OrderBy(static partition => partition.StartSector)];
        return isPartitioned && partitions.Length == sizes.Length
            ? partitions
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
