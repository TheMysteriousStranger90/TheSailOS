using TheSailOS.Core.Storage;

namespace TheSailOS.Core.History;

/// <summary>A file or directory as it was at some moment.</summary>
/// <param name="Path">Where it was.</param>
/// <param name="IsDirectory">Whether it was a directory.</param>
/// <param name="Size">The size of the file.</param>
/// <param name="State">What has become of it.</param>
/// <param name="IsLost">Its contents were not kept.</param>
public sealed record PastEntry(SailPath Path, bool IsDirectory, long Size, PastState State, bool IsLost);
