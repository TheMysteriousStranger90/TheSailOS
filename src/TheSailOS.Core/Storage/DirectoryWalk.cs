using TheSailOS.Core.Security;

namespace TheSailOS.Core.Storage;

/// <summary>Goes through a directory and everything below it. Directories the user may not read are left out.</summary>
public static class DirectoryWalk
{
    /// <param name="files">The files.</param>
    /// <param name="identity">Who looks.</param>
    /// <param name="directory">Where to begin.</param>
    /// <param name="onStep">Called for each entry. It may throw to end the walk.</param>
    public static IEnumerable<(FileEntry Entry, int Depth)> Enumerate(FileService files, Identity identity, SailPath directory, Action onStep)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(onStep);

        var pending = new Stack<(FileEntry Entry, int Depth)>();
        Push(files.List(identity, directory), 0);
        while (pending.TryPop(out (FileEntry Entry, int Depth) next))
        {
            onStep();
            yield return next;
            if (next.Entry.IsDirectory && ListOrNothing(next.Entry.Path) is { } children)
            {
                Push(children, next.Depth + 1);
            }
        }

        void Push(IReadOnlyList<FileEntry> entries, int depth)
        {
            foreach (FileEntry entry in entries.Reverse())
            {
                pending.Push((entry, depth));
            }
        }

        IReadOnlyList<FileEntry>? ListOrNothing(SailPath path)
        {
            try
            {
                return files.List(identity, path);
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
