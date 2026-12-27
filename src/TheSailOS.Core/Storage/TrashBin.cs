using System.Globalization;
using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Time;

namespace TheSailOS.Core.Storage;

/// <summary>
/// Deleted files of a user, kept in <c>~/.trash</c> until it is emptied. The files have numbers for names there; the
/// file <c>index</c> says where they were. Its lines stay when a file leaves the trash, because the time machine may put
/// the file back. All of it happens with the rights of the user.
/// </summary>
public sealed class TrashBin(FileService files, TimeProvider clock)
{
    internal const string DirectoryName = ".trash";
    internal const string Index = "index";
    private const string Directory = "~/" + DirectoryName;

    /// <summary>So many lines without a file are kept.</summary>
    private const int MaximumStaleLines = 500;
    private const string TimeFormat = "yyyy-MM-dd HH:mm";

    private readonly Lock _lock = new();

    /// <summary>Whether something is already in the trash, so that it can only be deleted for good.</summary>
    public static bool Contains(ShellSession session, SailPath path)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(path);
        return path.IsWithin(session.Resolve(Directory));
    }

    /// <summary>Whether something is on a stick. The trash is on the system disk, so it would have to be copied there first.</summary>
    public static bool IsTooFar(SailPath path) => VolumeTable.Contains(path);

    public IReadOnlyList<TrashItem> List(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        SailPath directory = session.Resolve(Directory);
        lock (_lock)
        {
            if (!Exists(session, directory))
            {
                return [];
            }

            Dictionary<string, FileEntry> entries = files.List(session.Identity, directory).ToDictionary(entry => entry.Name);
            var items = new List<TrashItem>();
            foreach (string line in ReadIndex(session, entries))
            {
                // Somebody may have changed the file; a line that makes no sense must not hide the others.
                if (line.Split('\t') is [var number, var time, var origin]
                    && entries.TryGetValue(number, out FileEntry? entry)
                    && int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                    && TimeInput.TryParse(time, out DateTime deleted)
                    && TryParsePath(origin) is { } path)
                {
                    items.Add(new TrashItem(id, path, deleted, entry));
                }
            }

            return [.. items.OrderByDescending(item => item.Id)];
        }
    }

    /// <summary>Moves a file or a directory into the trash.</summary>
    public void Add(ShellSession session, SailPath path)
    {
        ArgumentNullException.ThrowIfNull(session);
        SailPath directory = session.Resolve(Directory);
        lock (_lock)
        {
            if (IsTooFar(path))
            {
                throw new IOException($"{path} is not on the system disk. It can only be deleted for good.");
            }

            // This checks the rights before anything changes.
            FileEntry entry = files.GetDeletable(session.Identity, path);
            if (directory.IsWithin(entry.Path))
            {
                throw new ArgumentException($"{entry.Path} contains the trash itself.");
            }

            files.InOneStep(session.Identity, () =>
            {
                if (!Exists(session, directory))
                {
                    files.CreateDirectory(session.Identity, directory);
                }

                Dictionary<string, FileEntry> entries = files.List(session.Identity, directory).ToDictionary(existing => existing.Name);
                string[] lines = ReadIndex(session, entries);

                // A number is never used again, otherwise a line would stand for two files.
                int id = entries.Keys.Concat(lines.Select(NumberOf)).Select(name => int.TryParse(name, out int number) ? number : 0).DefaultIfEmpty().Max() + 1;

                // The line first: if the power fails in between, it stands for nothing and is left out.
                string added = $"{Name(id)}\t{clock.GetLocalNow().ToString(TimeFormat, CultureInfo.InvariantCulture)}\t{entry.Path}";
                IEnumerable<string> kept = lines.Where((line, position) => position >= lines.Length - MaximumStaleLines || entries.ContainsKey(NumberOf(line)));
                files.WriteAllBytes(
                    session.Identity, directory.Combine(Index), Encoding.UTF8.GetBytes(string.Concat(kept.Append(added).Select(line => line + "\n"))));
                files.Move(session.Identity, entry.Path, directory.Combine(Name(id)));
            });
        }
    }

    /// <summary>Puts something back where it was. If the name is taken it gets another one.</summary>
    /// <returns>Where it is now.</returns>
    /// <exception cref="IOException">The directory does not exist any more.</exception>
    public SailPath Restore(ShellSession session, TrashItem item)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(item);
        lock (_lock)
        {
            SailPath target = files.FindFreeName(session.Identity, item.Origin);
            files.Move(session.Identity, item.Entry.Path, target);
            return target;
        }
    }

    /// <summary>Takes something out of the trash. Only the time machine still has it.</summary>
    public void Delete(ShellSession session, TrashItem item)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(item);
        lock (_lock)
        {
            files.Delete(session.Identity, item.Entry.Path);
        }
    }

    public void Empty(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        lock (_lock)
        {
            SailPath directory = session.Resolve(Directory);
            if (Exists(session, directory))
            {
                files.InOneStep(session.Identity, () =>
                {
                    foreach (FileEntry entry in files.List(session.Identity, directory).Where(entry => entry.Name != Index))
                    {
                        files.Delete(session.Identity, entry.Path);
                    }
                });
            }
        }
    }

    private static string Name(int id) => id.ToString(CultureInfo.InvariantCulture);

    private static string NumberOf(string line) => line.Split('\t')[0];

    private static SailPath? TryParsePath(string text)
    {
        try
        {
            return SailPath.Parse(text);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private bool Exists(ShellSession session, SailPath path)
    {
        try
        {
            return files.GetEntry(session.Identity, path).IsDirectory;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private string[] ReadIndex(ShellSession session, Dictionary<string, FileEntry> entries) =>
        entries.TryGetValue(Index, out FileEntry? index)
            ? Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, index.Path)).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            : [];
}
