using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core.Storage;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Hardware;

internal sealed class DiskControl : IDiskControl
{
    public IReadOnlyList<DiskInfo> GetDisks() =>
        [.. StorageManager.Devices.Select(disk => new DiskInfo(disk.Name, SizeOf(disk), [.. StorageManager.GetPartitions(disk).Select(Describe)], MediaDrives.IsStick(disk)))];

    public VolumeSpace GetSpace() => SystemDisk.GetSpace();

    public string? FindProblem(string name) => Find(name) is { } disk ? SystemDisk.FindProblem(disk) : "there is no such disk";

    public bool HasBootMenu => SystemDisk.HasBootMenu;

    public bool SetUp(string name, object gate, Action<int> report) =>
        SystemDisk.SetUp(Find(name) ?? throw new InvalidOperationException($"There is no disk '{name}'."), gate, report);

    public void SetBootScreen(int width, int height) => SystemDisk.SetBootScreen(width, height);

    public bool UpdateSystem(object gate, Action<int> report) => SystemDisk.Update(gate, report);

    public string? FindFormatProblem(string name) =>
        Find(name) is not { } disk ? "there is no such disk"
        : !MediaDrives.IsStick(disk) ? "it is no USB stick"
        : SystemDisk.FindUse(disk);

    public void Format(string name, MediaFormat format, string label) =>
        MediaDrives.Format(Find(name) ?? throw new IOException($"{name} was taken out."), format, label);

    public IReadOnlyList<MediaInfo> GetMedia() => MediaDrives.Find();

    public byte[] Read(MediaInfo media, ulong sector, int count) => MediaDrives.Read(media, sector, count);

    public VolumeMount Mount(MediaInfo media, MediaFormat format) => MediaDrives.Mount(media, format);

    public void Unmount(string rootDirectory) => MediaDrives.Unmount(rootDirectory);

    private static IBlockDevice? Find(string name) => StorageManager.Devices.FirstOrDefault(device => device.Name == name);

    private static PartitionInfo Describe(Partition partition) => new(
        partition.Name,
        SizeOf(partition),
        ReferenceEquals(partition, SystemDisk.Current) ? PartitionUse.RunningSystem : SystemDisk.FindContents(partition));

    private static ulong SizeOf(IBlockDevice device) => device.BlockCount * device.BlockSize;
}
