using System.Globalization;
using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Planning;

/// <summary>Notes are ordinary text files in <c>~/Notes</c>, so that every other program can use them too.</summary>
public sealed class NoteBook(FileService files, TrashBin trash)
{
    private const string Directory = "~/Notes";
    private const string Extension = ".txt";
    private const int MaximumSize = 256 * 1024;

    /// <summary>All notes, the newest first.</summary>
    public IReadOnlyList<Note> Load(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        SailPath directory = session.Resolve(Directory);
        try
        {
            return
            [
                .. files.List(session.Identity, directory)
                    .Where(entry => !entry.IsDirectory && entry.Size <= MaximumSize && entry.Name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                    .Select(entry => Note.Create(entry.Path, Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, entry.Path))))
                    .OrderByDescending(note => GetNumber(note.Path)).ThenBy(note => note.Path.Name, StringComparer.OrdinalIgnoreCase),
            ];
        }
        catch (DirectoryNotFoundException)
        {
            return [];
        }
        catch (FileNotFoundException)
        {
            // Nobody has written a note yet.
            return [];
        }
    }

    /// <summary>Makes a new note with the next number for a name.</summary>
    public Note Create(ShellSession session, string text)
    {
        ArgumentNullException.ThrowIfNull(session);
        SailPath directory = session.Resolve(Directory);
        if (!files.List(session.Identity, directory.Parent).Any(entry => entry.Name.Equals(directory.Name, StringComparison.OrdinalIgnoreCase)))
        {
            files.CreateDirectory(session.Identity, directory);
        }

        int number = files.List(session.Identity, directory).Select(entry => GetNumber(entry.Path)).DefaultIfEmpty().Max() + 1;
        return Save(session, directory.Combine($"note-{number.ToString(CultureInfo.InvariantCulture)}{Extension}"), text);
    }

    public Note Save(ShellSession session, SailPath path, string text)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(text);
        files.WriteAllBytes(session.Identity, path, Encoding.UTF8.GetBytes(text));
        return Note.Create(path, text);
    }

    /// <summary>Puts a note into the trash.</summary>
    public void Delete(ShellSession session, SailPath path) => trash.Add(session, path);

    private static int GetNumber(SailPath path) =>
        int.TryParse(path.Name.AsSpan(path.Name.IndexOf('-', StringComparison.Ordinal) + 1).TrimEnd(Extension), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : 0;
}
