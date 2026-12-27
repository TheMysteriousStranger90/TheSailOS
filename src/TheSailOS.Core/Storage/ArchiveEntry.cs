namespace TheSailOS.Core.Storage;

/// <summary>A file or directory in an archive.</summary>
/// <param name="Names">The names on the way to it. All of them are allowed here, and none leads out of the archive.</param>
/// <param name="IsDirectory">Whether it is a directory.</param>
/// <param name="Size">In bytes, or -1 if the archive does not say it.</param>
public sealed record ArchiveEntry(IReadOnlyList<string> Names, bool IsDirectory, long Size)
{
    public string Path => string.Join('/', Names);
}
