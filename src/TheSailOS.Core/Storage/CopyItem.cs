namespace TheSailOS.Core.Storage;

/// <summary>A file or directory of a <see cref="CopyPlan"/>.</summary>
internal sealed record CopyItem(SailPath Path, bool IsDirectory, long Size);
