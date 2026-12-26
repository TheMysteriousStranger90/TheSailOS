namespace TheSailOS.Core.Storage;

/// <param name="Name">What the kernel calls it, for example <c>sata0</c>.</param>
/// <param name="Size">In bytes.</param>
/// <param name="Partitions">Its partitions in their order.</param>
public sealed record DiskInfo(string Name, ulong Size, IReadOnlyList<PartitionInfo> Partitions);
