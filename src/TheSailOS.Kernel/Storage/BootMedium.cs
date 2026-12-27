using System.Runtime.InteropServices;
using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.FileSystem.Iso9660;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core.Storage.Boot;

namespace TheSailOS.Kernel.Storage;

/// <summary>
/// The disc of TheSailOS, or a stick with the same contents. The system finds itself there to install itself. Dispose it to
/// let go of it.
/// </summary>
internal sealed class BootMedium : IDisposable
{
    private const string MountPoint = "/bootmedium";

    /// <summary>The driver for the file system of the disc, bound to <see cref="s_whole"/>.</summary>
    private const string Driver = "bootmedium";

    private static readonly WholeDevice s_whole = new();

    /// <summary>Where a disc has the mark of its file system.</summary>
    private const int MarkPosition = 32769;

    private BootMedium(IBlockDevice device, byte[] loader) => (Device, Loader) = (device, loader);

    public IBlockDevice Device { get; }

    /// <summary>The first sectors, from which a BIOS starts.</summary>
    public byte[] Loader { get; }

    public static string Root => MountPoint;

    /// <summary>Whether a disk begins like the disc of TheSailOS. It may be the one the computer has started from.</summary>
    public static bool Is(IBlockDevice device) => ReadLoader(device) is not null;

    /// <returns><see langword="null"/> if there is none.</returns>
    public static BootMedium? Open()
    {
        foreach (IBlockDevice device in StorageManager.Devices)
        {
            if (ReadLoader(device) is not { } loader)
            {
                continue;
            }

            // Its table of partitions is for firmware only: the file system begins at the first sector. Cosmos mounts only the
            // partitions it knows, or the device a driver was made for.
            s_whole.Device = device;
            if (VfsManager.TryMount(Driver, "", MountFlags.ReadOnly, MountPoint, out _))
            {
                if (BootFiles.AreIn(MountPoint) && BootFiles.IsFor(MountPoint, RuntimeInformation.ProcessArchitecture))
                {
                    return new BootMedium(device, loader);
                }

                VfsManager.TryUnmount(MountPoint);
            }
        }

        return null;
    }

    /// <summary>Tells Cosmos about the driver. Call it once.</summary>
    public static void Register() => VfsManager.RegisterFileSystem(Driver, new Iso9660FileSystemType(s_whole));

    public void Dispose() => VfsManager.TryUnmount(MountPoint);

    private static byte[]? ReadLoader(IBlockDevice device)
    {
        const int Needed = MarkPosition + 5;

        int blocks = (Needed + (int)device.BlockSize - 1) / (int)device.BlockSize;
        if (device.BlockCount < (ulong)blocks)
        {
            return null;
        }

        byte[] start = new byte[blocks * (int)device.BlockSize];
        try
        {
            device.ReadBlock(0, (ulong)blocks, start);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            // No disc in the drive.
            return null;
        }

        return BootSector.IsLoader(start) && start.AsSpan(MarkPosition).StartsWith("CD001"u8)
            ? start[..(BootSector.Count * BootSector.SectorSize)]
            : null;
    }

    /// <summary>A driver keeps its device for ever, so this one passes on to the one that is there now.</summary>
    private sealed class WholeDevice : IBlockDevice
    {
        public IBlockDevice? Device { get; set; }

        public string Name => Current.Name;

        public ulong BlockCount => Current.BlockCount;

        public ulong BlockSize => Current.BlockSize;

        private IBlockDevice Current => Device ?? throw new IOException("There is no disc.");

        public void ReadBlock(ulong blockNo, ulong blockCount, Span<byte> data) => Current.ReadBlock(blockNo, blockCount, data);

        public void WriteBlock(ulong blockNo, ulong blockCount, ReadOnlySpan<byte> data) => throw new IOException("The disc is read-only.");

        public void Flush()
        {
        }
    }
}
