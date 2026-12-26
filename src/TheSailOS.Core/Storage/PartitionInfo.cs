namespace TheSailOS.Core.Storage;

/// <param name="Name">What the kernel calls it.</param>
/// <param name="Size">In bytes.</param>
/// <param name="Use">What is on it.</param>
public sealed record PartitionInfo(string Name, ulong Size, PartitionUse Use);
