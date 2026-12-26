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

    private static PartitionInfo Describe(Partition partition) => new(
        partition.Name,
        SizeOf(partition),
        ReferenceEquals(partition, SystemDisk.Current) ? PartitionUse.RunningSystem
            : SystemDisk.IsSystemVolume(partition) ? PartitionUse.AnotherSystem
            : PartitionUse.Other);

    private static ulong SizeOf(IBlockDevice device) => device.BlockCount * device.BlockSize;
}
