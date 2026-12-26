using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Planning;

/// <summary>
/// A list in the home directory of a user, one line for each item. Users may edit the file, so a line that makes no
/// sense is left out and does not hide the others.
/// </summary>
public abstract class UserList<T>(FileService files, string fileName)
    where T : class
{
    private readonly Lock _lock = new();
    private int _revision;

    /// <summary>Rises when a list was saved, so that whoever keeps a copy reads it again.</summary>
    public int Revision => Volatile.Read(ref _revision);

    public IReadOnlyList<T> Load(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        lock (_lock)
        {
            return UserShellFiles.Exists(files, session, Path)
                ? [.. Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, session.Resolve(Path)))
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => Parse(line.TrimEnd('\r').Split('\t'))).OfType<T>()]
                : [];
        }
    }

    /// <summary>Reads the list, changes it and writes it back.</summary>
    /// <returns>The new list.</returns>
    public IReadOnlyList<T> Change(ShellSession session, Func<IReadOnlyList<T>, IEnumerable<T>> change)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(change);
        lock (_lock)
        {
            T[] items = [.. change(Load(session))];
            files.WriteAllBytes(session.Identity, session.Resolve(Path), Encoding.UTF8.GetBytes(string.Concat(items.Select(item => string.Join('\t', Format(item)) + "\n"))));
            Interlocked.Increment(ref _revision);
            return items;
        }
    }

    protected abstract IEnumerable<string> Format(T item);

    /// <returns><see langword="null"/> if the line makes no sense.</returns>
    protected abstract T? Parse(string[] fields);

    /// <summary>A text has to stay on its line.</summary>
    protected static string OneLine(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Concat(text.Select(character => char.IsControl(character) ? ' ' : character)).Trim();
    }

    private string Path => "~/" + fileName;
}
