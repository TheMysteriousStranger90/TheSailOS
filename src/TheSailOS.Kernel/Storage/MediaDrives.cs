using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.FileSystem.Fat;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core.Storage;
using TheSailOS.Kernel.Hardware;

namespace TheSailOS.Kernel.Storage;

/// <summary>Sticks and discs. The disk with the running system is none, even if it is a stick.</summary>
internal static class MediaDrives
{
    public const string DiscDriver = "iso9660";
    public const string LinuxDriver = "ext2";
    private const ulong Mebibyte = 1024 * 1024;
    private const ulong SmallestStick = 8 * Mebibyte;

    /// <summary>Below it FAT32 would need clusters of one sector, which makes everything slow.</summary>
    private const ulong SmallestFat32 = 270 * Mebibyte;
    private const int FatLabelLength = 11;
    private const byte LinuxSystemId = 0x83;
    private const string MountPrefix = "/volume";

    /// <summary>The driver for USB disks gives them names with this beginning, and StorageManager does not say more.</summary>
    private const string UsbPrefix = "usb";

    /// <summary>StorageManager makes new partitions for each disk that comes, so they tell one stick from the next.</summary>
    public static IReadOnlyList<MediaInfo> Find() =>
        [.. StorageManager.Partitions.Where(static partition => KindOf(partition) is not null && !ReferenceEquals(partition.Host, SystemDisk.Current?.Host))
            .Select(static partition => new MediaInfo(partition.Name, KindOf(partition)!.Value, partition.BlockCount * partition.BlockSize, (int)partition.BlockSize, partition))];

    public static byte[] Read(MediaInfo media, ulong sector, int count)
    {
        var partition = (Partition)media.Handle;
        if (sector + (ulong)count > partition.BlockCount)
        {
            throw new IOException("The volume ends before that.");
        }

        byte[] sectors = new byte[count * media.SectorSize];
        partition.ReadBlock(sector, (ulong)count, sectors);
        return sectors;
    }

    public static VolumeMount Mount(MediaInfo media, MediaFormat format)
    {
        string root = Enumerable.Range(0, int.MaxValue).Select(static number => $"{MountPrefix}{number}").First(static path => !VfsManager.TryGetMount(path, out _));
        MountFlags flags = media.Kind == MediaKind.Disc || format == MediaFormat.Ext2ReadOnly ? MountFlags.ReadOnly : MountFlags.None;
        string driver = format switch
        {
            MediaFormat.Iso9660 => DiscDriver,
            MediaFormat.Ext2 or MediaFormat.Ext2ReadOnly => LinuxDriver,
            _ => SystemDisk.DiskDriver,
        };
        return VfsManager.TryMount(driver, (Partition)media.Handle, flags, root, out VfsMount? mount)
            ? new VolumeMount(root, mount.IsReadOnly, format == MediaFormat.Fat ? static (_, _) => false : IsLink)
            : throw new IOException($"{media.Id} cannot be read. It is damaged, or was just taken out.");
    }

    public static bool IsStick(IBlockDevice disk) =>
        disk is not IRemovableMedia { IsReadOnly: true } && disk.Name.StartsWith(UsbPrefix, StringComparison.Ordinal);

    /// <summary>Erases a stick and makes one empty volume on it.</summary>
    public static void Format(IBlockDevice disk, MediaFormat format, string label)
    {
        bool isLinux = format == MediaFormat.Ext2;
        ulong size = disk.BlockCount * disk.BlockSize;
        if (size < SmallestStick || disk.BlockCount > uint.MaxValue)
        {
            throw new IOException($"{disk.Name} is too small or too large for this.");
        }

        Partition partition = SystemDisk.MakePartition(disk, isLinux ? LinuxSystemId : SystemDisk.Fat32SystemId);

        // What was there before must not be found any more: each format leaves the place alone where the other has its mark.
        const int FirstSectors = 8;
        partition.WriteBlock(0, FirstSectors, new byte[FirstSectors * (int)partition.BlockSize]);

        if (isLinux)
        {
            Ext2Formatter.Format(partition.BlockCount * partition.BlockSize, label, HardwareClock.Instance.GetUtcNow(), (place, bytes) =>
                partition.WriteBlock(place / partition.BlockSize, (ulong)bytes.Length / partition.BlockSize, bytes));
        }
        else
        {
            var options = new FatFormatOptions
            {
                Type = size >= SmallestFat32 ? FatType.Fat32 : FatType.Unknown,
                VolumeLabel = label.Length > 0 ? label.PadRight(FatLabelLength) : null,
            };
            if (!VfsManager.TryFormat(SystemDisk.DiskDriver, partition, options))
            {
                throw new IOException($"{disk.Name} could not be formatted.");
            }
        }

        disk.Flush();

        // The service looks at the stick as if it had just been plugged in.
        StorageManager.RescanPartitions(disk);
    }

    public static void Unmount(string rootDirectory) => VfsManager.TryUnmount(rootDirectory);

    /// <summary>Looks at a name itself, while everything else in the kernel goes where a link leads.</summary>
    private static bool IsLink(string directory, string name)
    {
        if (!VfsManager.TryOpenDirectory(directory, out IVfsDirectoryHandle? handle))
        {
            return false;
        }

        using (handle)
        {
            // What cannot be looked at is not trusted.
            return handle.Inode.InodeOperations.Lookup(handle.Inode, name, out IVfsInode? entry)
                && (!entry.InodeOperations.GetAttr(entry, out VfsStat stat) || stat.IsSymbolicLink);
        }
    }

    private static MediaKind? KindOf(Partition partition) =>
        partition.Host is IRemovableMedia { IsReadOnly: true } ? MediaKind.Disc
        : partition.Host.Name.StartsWith(UsbPrefix, StringComparison.Ordinal) ? MediaKind.Usb
        : null;
}
