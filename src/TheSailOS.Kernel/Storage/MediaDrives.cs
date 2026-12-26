using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core.Storage;

namespace TheSailOS.Kernel.Storage;

/// <summary>Sticks and discs. The disk with the running system is none, even if it is a stick.</summary>
internal static class MediaDrives
{
    public const string DiscDriver = "iso9660";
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

    public static (string RootDirectory, bool IsReadOnly) Mount(MediaInfo media, MediaFormat format)
    {
        string root = Enumerable.Range(0, int.MaxValue).Select(static number => $"{MountPrefix}{number}").First(static path => !VfsManager.TryGetMount(path, out _));
        MountFlags flags = media.Kind == MediaKind.Disc ? MountFlags.ReadOnly : MountFlags.None;
        return VfsManager.TryMount(format == MediaFormat.Iso9660 ? DiscDriver : SystemDisk.DiskDriver, (Partition)media.Handle, flags, root, out VfsMount? mount)
            ? (root, mount.Flags.HasFlag(MountFlags.ReadOnly))
            : throw new IOException($"{media.Id} cannot be read. It is damaged, or was just taken out.");
    }

    public static void Unmount(string rootDirectory) => VfsManager.TryUnmount(rootDirectory);

    private static MediaKind? KindOf(Partition partition) =>
        partition.Host is IRemovableMedia { IsReadOnly: true } ? MediaKind.Disc
        : partition.Host.Name.StartsWith(UsbPrefix, StringComparison.Ordinal) ? MediaKind.Usb
        : null;
}
