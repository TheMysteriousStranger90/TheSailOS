using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

/// <summary>Goes through a directory and everything below it. Directories the user may not read are left out.</summary>
internal static class DirectoryWalk
{
    public static IEnumerable<(FileEntry Entry, int Depth)> Enumerate(CommandContext context, FileService files, SailPath directory)
    {
        var pending = new Stack<(FileEntry Entry, int Depth)>();
        Push(files.List(context.Session.Identity, directory), 0);
        while (pending.TryPop(out (FileEntry Entry, int Depth) next))
        {
            context.Terminal.ThrowIfInterrupted();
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
                return files.List(context.Session.Identity, path);
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
