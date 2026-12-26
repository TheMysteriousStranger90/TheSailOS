namespace TheSailOS.Core.Storage;

/// <param name="Partition">Where the volume is, or <see langword="null"/> if it is in memory.</param>
/// <param name="Total">Its size in bytes.</param>
/// <param name="Free">What is free, in bytes.</param>
public sealed record VolumeSpace(string? Partition, ulong Total, ulong Free);
