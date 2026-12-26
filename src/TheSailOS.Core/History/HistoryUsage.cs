namespace TheSailOS.Core.History;

/// <param name="Steps">How many steps are kept.</param>
/// <param name="Bytes">The room the old contents take.</param>
/// <param name="Oldest">The time of the first step, or <see langword="null"/> if there is none.</param>
/// <param name="Lost">Contents that could not be kept since the start, for example because the disk was full.</param>
public sealed record HistoryUsage(int Steps, long Bytes, DateTimeOffset? Oldest, int Lost);
