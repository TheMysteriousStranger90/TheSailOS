using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core.Storage;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Hardware;

internal sealed class DiskControl : IDiskControl
{
    public IReadOnlyList<DiskInfo> GetDisks() =>
        [.. StorageManager.Devices.Select(disk => new DiskInfo(disk.Name, SizeOf(disk), [.. StorageManager.GetPartitions(disk).Select(Describe)]))];

    public VolumeSpace GetSpace() => SystemDisk.GetSpace();

    public string? FindProblem(string name) => Find(name) is { } disk ? SystemDisk.FindProblem(disk) : "there is no such disk";

    public void SetUp(string name) =>
        SystemDisk.SetUp(Find(name) ?? throw new InvalidOperationException($"There is no disk '{name}'."));

    public IReadOnlyList<MediaInfo> GetMedia() => MediaDrives.Find();

    public byte[] Read(MediaInfo media, ulong sector, int count) => MediaDrives.Read(media, sector, count);

    public (string RootDirectory, bool IsReadOnly) Mount(MediaInfo media, MediaFormat format) => MediaDrives.Mount(media, format);

    public void Unmount(string rootDirectory) => MediaDrives.Unmount(rootDirectory);

    private static IBlockDevice? Find(string name) => StorageManager.Devices.FirstOrDefault(device => device.Name == name);

    private static PartitionInfo Describe(Partition partition) => new(
        partition.Name,
        SizeOf(partition),
        ReferenceEquals(partition, SystemDisk.Current) ? PartitionUse.RunningSystem
            : SystemDisk.IsSystemVolume(partition) ? PartitionUse.AnotherSystem
            : PartitionUse.Other);

    private static ulong SizeOf(IBlockDevice device) => device.BlockCount * device.BlockSize;
}
