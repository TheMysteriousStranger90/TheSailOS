using TheSailOS.Core.Storage;

namespace TheSailOS.Core.History;

/// <summary>Earlier contents of a file.</summary>
/// <param name="Number">1 is the version before the current one.</param>
/// <param name="Path">The name the file had then.</param>
/// <param name="StepId">The step that has replaced it. The version was there at the moment before.</param>
/// <param name="Since">When it was written, or <see langword="null"/> if that was before the history begins.</param>
/// <param name="Until">When it was replaced.</param>
/// <param name="User">Who has replaced it.</param>
/// <param name="Size">In bytes.</param>
/// <param name="IsLost">Its contents were not kept.</param>
public sealed record FileVersion(
    int Number, SailPath Path, int StepId, DateTimeOffset? Since, DateTimeOffset Until, string User, long Size, bool IsLost);
