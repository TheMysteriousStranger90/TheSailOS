using TheSailOS.Core.History;
using TheSailOS.Core.Security;

namespace TheSailOS.Core.Storage;

/// <summary>
/// Files as users see them. Every operation takes the identity of the caller, and this class is the only
/// place that decides whether it is allowed.
/// </summary>
/// <remarks>
/// Paths are compared with the directory listings of the disk, name by name. FAT also opens files by their
/// short names (<c>ALEXAN~1</c>), and a check by the typed text alone would miss the permissions recorded
/// under the real name.
/// </remarks>
/// <param name="store">The disk.</param>
/// <param name="catalog">Owners and permissions.</param>
/// <param name="history">Remembers how files were before, or <see langword="null"/> if nobody does.</param>
public sealed class FileService(DiskStore store, PermissionCatalog catalog, FileHistory? history = null)
{
    private static readonly SailPath s_system = SailPath.Parse("/System");
    private static readonly SailPath s_home = SailPath.Parse("/Home");

    public FileEntry GetEntry(Identity identity, SailPath path)
    {
        lock (store.SyncRoot)
        {
            return Describe(ResolveExisting(identity, path));
        }
    }

    /// <summary>The contents of a directory: directories first, then files, both by name.</summary>
    public IReadOnlyList<FileEntry> List(Identity identity, SailPath directory)
    {
        lock (store.SyncRoot)
        {
            SailPath path = ResolveExisting(identity, directory);
            RequireDirectory(path);
            Require(identity, path, Access.Read);

            return
            [
                .. store.GetNames(path)
                    .Select(name => Describe(path.Combine(name)))
                    .OrderByDescending(entry => entry.IsDirectory)
                    .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            ];
        }
    }

    /// <summary>Checks that a user may make a directory the current one, and returns its real spelling.</summary>
    public SailPath Enter(Identity identity, SailPath directory)
    {
        lock (store.SyncRoot)
        {
            SailPath path = ResolveExisting(identity, directory);
            RequireDirectory(path);
            Require(identity, path, Access.Enter);
            return path;
        }
    }

    public byte[] ReadAllBytes(Identity identity, SailPath path)
    {
        lock (store.SyncRoot)
        {
            SailPath file = ResolveExisting(identity, path);
            RequireFile(file);
            Require(identity, file, Access.Read);
            return store.ReadAllBytes(file);
        }
    }

    /// <summary>Replaces the contents of a file or creates it. An existing file keeps its owner.</summary>
    public void WriteAllBytes(Identity identity, SailPath path, ReadOnlySpan<byte> contents)
    {
        lock (store.SyncRoot)
        {
            (SailPath file, bool exists) = Resolve(identity, path);
            if (exists)
            {
                RequireFile(file);
                Require(identity, file, Access.Write);
                history?.NoteWrite(identity, file, contents, catalog.Get(file, isDirectory: false));
                Write(file, contents);
            }
            else
            {
                RequireChange(identity, file.Parent);
                history?.NoteCreate(identity, file);
                Write(file, contents);
                catalog.SetCreator(file, identity, isDirectory: false);
            }
        }
    }

    /// <summary>Adds to the end of a file or creates it.</summary>
    public void Append(Identity identity, SailPath path, ReadOnlySpan<byte> contents)
    {
        lock (store.SyncRoot)
        {
            (SailPath file, bool exists) = Resolve(identity, path);
            if (!exists)
            {
                WriteAllBytes(identity, path, contents);
                return;
            }

            RequireFile(file);
            Require(identity, file, Access.Write);
            history?.NoteAppend(identity, file, catalog.Get(file, isDirectory: false));
            store.Append(file, contents);
        }
    }

    /// <summary>Checks that the caller may write a file, whether it exists or not, without touching it.</summary>
    public void RequireWritable(Identity identity, SailPath path)
    {
        lock (store.SyncRoot)
        {
            (SailPath file, bool exists) = Resolve(identity, path);
            if (exists)
            {
                RequireFile(file);
                Require(identity, file, Access.Write);
            }
            else
            {
                RequireChange(identity, file.Parent);
            }
        }
    }

    /// <summary>Checks that the caller may start a script by its name.</summary>
    public void RequireExecutable(Identity identity, SailPath path)
    {
        lock (store.SyncRoot)
        {
            SailPath file = ResolveExisting(identity, path);
            RequireFile(file);
            Require(identity, file, Access.Enter);
        }
    }

    public void CreateDirectory(Identity identity, SailPath path)
    {
        lock (store.SyncRoot)
        {
            SailPath directory = ResolveNew(identity, path);
            RequireChange(identity, directory.Parent);
            history?.NoteCreate(identity, directory, isEmptyDirectory: true);
            store.CreateDirectory(directory);
            catalog.SetCreator(directory, identity, isDirectory: true);
        }
    }

    /// <summary>Checks that the caller may delete something, without doing it, so that a question can come first.</summary>
    public FileEntry GetDeletable(Identity identity, SailPath path)
    {
        lock (store.SyncRoot)
        {
            SailPath target = ResolveExisting(identity, path);
            RequireMovable(target);
            RequireChange(identity, target.Parent);
            if (store.DirectoryExists(target))
            {
                RequireChangeInside(identity, target);
            }

            return Describe(target);
        }
    }

    /// <summary>Deletes a file, or a directory with its contents. Nothing is deleted unless all of it may be.</summary>
    public void Delete(Identity identity, SailPath path)
    {
        lock (store.SyncRoot)
        {
            SailPath target = GetDeletable(identity, path).Path;
            history?.NoteDelete(identity, target, catalog);
            if (store.DirectoryExists(target))
            {
                store.DeleteDirectory(target);
            }
            else
            {
                store.DeleteFile(target);
            }

            catalog.Remove(target);
        }
    }

    /// <summary>Copies byte by byte, so any kind of file survives. The copy belongs to the caller.</summary>
    /// <param name="identity">The caller.</param>
    /// <param name="source">A file or a directory.</param>
    /// <param name="destination">The new name, or an existing directory to copy into.</param>
    public SailPath Copy(Identity identity, SailPath source, SailPath destination)
    {
        lock (store.SyncRoot)
        {
            SailPath from = ResolveExisting(identity, source);
            SailPath to = ResolveTarget(identity, from, destination);
            RequireChange(identity, to.Parent);
            history?.NoteCreate(identity, to);
            CopyWhole(identity, from, to);
            return to;
        }
    }

    /// <summary>Looks what a copy consists of, and whether the caller may do it.</summary>
    /// <param name="identity">The caller.</param>
    /// <param name="source">A file or a directory.</param>
    /// <param name="destination">The new name, or an existing directory to copy into.</param>
    /// <param name="isMove">Whether the source is to be deleted afterwards.</param>
    internal CopyPlan PlanCopy(Identity identity, SailPath source, SailPath destination, bool isMove)
    {
        lock (store.SyncRoot)
        {
            SailPath from = isMove ? GetDeletable(identity, source).Path : ResolveExisting(identity, source);
            SailPath to = ResolveTarget(identity, from, destination);
            RequireChange(identity, to.Parent);
            return new CopyPlan(from, to, ListTree(identity, from));
        }
    }

    /// <summary>Gives a finished copy its name. With a move the source goes at the same time, as one step.</summary>
    /// <exception cref="IOException">Something has changed meanwhile.</exception>
    internal void Complete(Identity identity, CopyPlan plan, SailPath part, bool isMove)
    {
        lock (store.SyncRoot)
        {
            // Somebody may have written to a file that was copied already. It must not be deleted then.
            if (isMove && !ListTree(identity, plan.From).SequenceEqual(plan.Items))
            {
                throw new IOException($"{plan.From} has changed while it was moved. It is still there.");
            }

            InOneStep(identity, () =>
            {
                Adopt(identity, part, plan.To);
                if (isMove)
                {
                    Delete(identity, plan.From);
                }
            });
        }
    }

    /// <summary>What <see cref="MakeRoom"/> could give back at most.</summary>
    internal long RoomOfHistory => history?.Usage.Bytes ?? 0;

    /// <summary>Gives up some old versions, because what users do now is more important.</summary>
    internal bool MakeRoom() => history?.MakeRoom() == true;

    /// <summary>A name in the same directory that nobody uses yet: <c>a.txt</c>, <c>a (2).txt</c> and so on.</summary>
    public SailPath FindFreeName(Identity identity, SailPath path)
    {
        ArgumentNullException.ThrowIfNull(path);

        lock (store.SyncRoot)
        {
            string stem = global::System.IO.Path.GetFileNameWithoutExtension(path.Name);
            string extension = global::System.IO.Path.GetExtension(path.Name);
            if (stem.Length == 0)
            {
                (stem, extension) = (path.Name, "");
            }

            SailPath candidate = path;
            for (int number = 2; Resolve(identity, candidate).Exists; number++)
            {
                candidate = path.Parent.Combine($"{stem} ({number}){extension}");
            }

            return candidate;
        }
    }

    /// <summary>Moves or renames. Owner and permissions stay as they were.</summary>
    /// <param name="identity">The caller.</param>
    /// <param name="source">A file or a directory.</param>
    /// <param name="destination">The new name, or an existing directory to move into.</param>
    public SailPath Move(Identity identity, SailPath source, SailPath destination)
    {
        lock (store.SyncRoot)
        {
            SailPath from = ResolveExisting(identity, source);
            RequireMovable(from);
            SailPath to = ResolveTarget(identity, from, destination);
            RequireChange(identity, from.Parent);
            RequireChange(identity, to.Parent);
            if (!store.AreOnOneVolume(from, to))
            {
                // Everything has to be there before anything is deleted here.
                GetDeletable(identity, from);
                InOneStep(identity, () =>
                {
                    history?.NoteCreate(identity, to);
                    CopyWhole(identity, from, to);
                    Delete(identity, from);
                });
                return to;
            }

            bool isDirectory = store.DirectoryExists(from);
            history?.NoteMove(identity, from, to);
            store.Move(from, to);
            catalog.Move(from, to, isDirectory);
            return to;
        }
    }

    /// <summary>Gives a user a file or a directory that a part of the system has made aside. Nothing is copied.</summary>
    /// <param name="identity">Who gets it.</param>
    /// <param name="source">Where it is. The caller answers for it: this path is not checked.</param>
    /// <param name="target">A name that is not taken yet.</param>
    internal void Adopt(Identity identity, SailPath source, SailPath target)
    {
        lock (store.SyncRoot)
        {
            SailPath file = ResolveNew(identity, target);
            RequireChange(identity, file.Parent);
            history?.NoteCreate(identity, file);
            if (store.AreOnOneVolume(source, file))
            {
                store.Move(source, file);
            }
            else
            {
                CopyFile(source, file);
                store.DeleteFile(source);
            }

            catalog.SetCreator(file, identity, store.DirectoryExists(file));
        }
    }

    /// <summary>
    /// Puts a file that a part of the system has made in <c>/System</c> in the place of one of a user, or gives it to
    /// them if there is none. What was there before keeps its owner and its permissions, and has a version in the history.
    /// </summary>
    /// <param name="identity">Who wants it.</param>
    /// <param name="source">Where it is. The caller answers for it: this path is not checked.</param>
    /// <param name="target">A file, whether it exists or not.</param>
    internal void Replace(Identity identity, SailPath source, SailPath target)
    {
        lock (store.SyncRoot)
        {
            (SailPath file, bool exists) = Resolve(identity, target);
            if (!exists)
            {
                Adopt(identity, source, target);
                return;
            }

            RequireFile(file);
            Require(identity, file, Access.Write);
            Ownership ownership = catalog.Get(file, isDirectory: false);
            InOneStep(identity, () =>
            {
                Delete(identity, file);
                Adopt(identity, source, file);
                if (!VolumeTable.Contains(file))
                {
                    catalog.Set(file, ownership, isDirectory: false);
                }
            });
        }
    }

    /// <summary>Opens a file of any size to read parts of it.</summary>
    public FileReader OpenReader(Identity identity, SailPath path)
    {
        lock (store.SyncRoot)
        {
            SailPath file = ResolveExisting(identity, path);
            RequireFile(file);
            Require(identity, file, Access.Read);
            return new FileReader(store, file, store.GetFileSize(file));
        }
    }

    /// <summary>Reads a file of any size piece by piece. The disk is free for others between two pieces.</summary>
    /// <param name="identity">The caller.</param>
    /// <param name="path">The file.</param>
    /// <param name="start">The first byte wanted.</param>
    /// <param name="read">Gets the pieces, without the disk being locked.</param>
    internal void ReadInPieces(Identity identity, SailPath path, long start, Action<ReadOnlySpan<byte>> read)
    {
        SailPath file;
        lock (store.SyncRoot)
        {
            file = ResolveExisting(identity, path);
            RequireFile(file);
            Require(identity, file, Access.Read);
        }

        store.ReadInPieces(file, start, read);
    }

    /// <summary>Changes permissions, owner or group. Owners may change permissions; the rest needs an administrator.</summary>
    public FileEntry SetOwnership(
        Identity identity, SailPath path, PermissionSet? permissions = null, string? owner = null, string? group = null)
    {
        ArgumentNullException.ThrowIfNull(identity);

        lock (store.SyncRoot)
        {
            SailPath target = ResolveExisting(identity, path);
            bool isDirectory = store.DirectoryExists(target);
            Ownership current = catalog.Get(target, isDirectory);

            bool mayChange = identity.IsAdministrator || (identity.Is(current.Owner) && owner is null && group is null);
            if (!mayChange)
            {
                throw Denied(target);
            }

            catalog.Set(
                target,
                new Ownership(owner ?? current.Owner, group ?? current.Group, permissions ?? current.Permissions),
                isDirectory);
            return Describe(target);
        }
    }

    /// <summary>Does several things as one step, which is taken back at once.</summary>
    public void InOneStep(Identity identity, Action change) => InOneStep(identity, StepKind.Normal, reference: 0, change);

    internal void InOneStep(Identity identity, StepKind kind, int reference, Action change)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(change);

        lock (store.SyncRoot)
        {
            using (history?.Begin(identity.Name, kind, reference))
            {
                change();
                history?.CompleteStep();
            }
        }
    }

    /// <summary>Gives a file that comes back the owner and the permissions it had.</summary>
    internal void GiveBack(SailPath path, Ownership? ownership)
    {
        if (ownership is not null && !VolumeTable.Contains(path))
        {
            lock (store.SyncRoot)
            {
                catalog.Set(path, ownership, store.DirectoryExists(path));
            }
        }
    }

    /// <summary>If the disk is full, the history gives room back: what the user writes now is more important.</summary>
    private void Write(SailPath file, ReadOnlySpan<byte> contents)
    {
        try
        {
            store.WriteAllBytes(file, contents);
        }
        catch (IOException) when (history?.MakeRoom() == true)
        {
            store.WriteAllBytes(file, contents);
        }
    }

    private static UnauthorizedAccessException Denied(SailPath path) => new($"Access to {path} is denied.");

    private static bool IsProtected(SailPath path) =>
        path.IsRoot || path.IsWithin(s_system) || path.Value.Equals(s_home.Value, StringComparison.OrdinalIgnoreCase)
        || path == VolumeTable.Directory || path.Parent == VolumeTable.Directory;

    /// <summary>The directories the system relies on stay where they are, whoever asks.</summary>
    private static void RequireMovable(SailPath path)
    {
        if (IsProtected(path))
        {
            throw new UnauthorizedAccessException($"{path} belongs to the system.");
        }
    }

    private List<CopyItem> ListTree(Identity identity, SailPath path)
    {
        var items = new List<CopyItem>();
        var waiting = new Stack<SailPath>([path]);
        while (waiting.TryPop(out SailPath? current))
        {
            bool isDirectory = store.DirectoryExists(current);
            Require(identity, current, isDirectory ? Access.Read | Access.Enter : Access.Read);
            items.Add(new CopyItem(current, isDirectory, isDirectory ? 0 : store.GetFileSize(current)));
            if (isDirectory)
            {
                foreach (string name in store.GetNames(current))
                {
                    waiting.Push(current.Combine(name));
                }
            }
        }

        return items;
    }

    /// <summary>Copies all of it or nothing: a stick may be full, or somebody pulls it out.</summary>
    private void CopyWhole(Identity identity, SailPath from, SailPath to)
    {
        try
        {
            CopyTree(identity, from, to);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            TryDiscard(to);
            throw;
        }
    }

    private void CopyFile(SailPath from, SailPath to)
    {
        try
        {
            store.CopyFile(from, to);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            TryDiscard(to);
            throw;
        }
    }

    /// <summary>Removes the beginning of a copy. It did not exist before, so nothing else gets lost.</summary>
    private void TryDiscard(SailPath path)
    {
        try
        {
            if (store.DirectoryExists(path))
            {
                store.DeleteDirectory(path);
            }
            else if (store.FileExists(path))
            {
                store.DeleteFile(path);
            }

            catalog.Remove(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // The disk is gone, and what is on it cannot be reached. The first problem is the one to tell.
        }
    }

    private void CopyTree(Identity identity, SailPath from, SailPath to)
    {
        Require(identity, from, Access.Read);

        if (!store.DirectoryExists(from))
        {
            store.CopyFile(from, to);
            catalog.SetCreator(to, identity, isDirectory: false);
            return;
        }

        Require(identity, from, Access.Enter);
        store.CreateDirectory(to);
        catalog.SetCreator(to, identity, isDirectory: true);
        foreach (string name in store.GetNames(from))
        {
            CopyTree(identity, from.Combine(name), to.Combine(name));
        }
    }

    private SailPath ResolveExisting(Identity identity, SailPath path)
    {
        (SailPath resolved, bool exists) = Resolve(identity, path);
        return exists ? resolved : throw new FileNotFoundException($"{path} does not exist.");
    }

    private SailPath ResolveNew(Identity identity, SailPath path)
    {
        (SailPath resolved, bool exists) = Resolve(identity, path);
        return exists ? throw new IOException($"{resolved} already exists.") : resolved;
    }

    private SailPath ResolveTarget(Identity identity, SailPath source, SailPath destination)
    {
        (SailPath to, bool exists) = Resolve(identity, destination);
        if (exists && store.DirectoryExists(to))
        {
            to = ResolveNew(identity, to.Combine(source.Name));
        }
        else if (exists)
        {
            throw new IOException($"{to} already exists.");
        }

        return to.IsWithin(source) ? throw new IOException($"{source} cannot be put inside itself.") : to;
    }

    /// <summary>Walks the path from the root. Each directory must let the caller in before its names are looked at.</summary>
    private (SailPath Path, bool Exists) Resolve(Identity identity, SailPath path)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(path);

        SailPath current = SailPath.Root;
        IReadOnlyList<string> segments = path.Segments;

        for (int i = 0; i < segments.Count; i++)
        {
            Require(identity, current, Access.Enter);
            if (FindName(current, segments[i]) is { } name)
            {
                current = current.Combine(name);
                bool isLast = i == segments.Count - 1;
                if (!isLast && !store.DirectoryExists(current))
                {
                    throw new DirectoryNotFoundException($"{current} is not a directory.");
                }

                continue;
            }

            SailPath missing = current.Combine(segments[i]);
            if (store.Exists(missing))
            {
                throw new UnauthorizedAccessException($"{missing} is another spelling of an existing name. Use the full name.");
            }

            return i == segments.Count - 1
                ? (missing, false)
                : throw new DirectoryNotFoundException($"{missing} does not exist.");
        }

        return (current, true);
    }

    private string? FindName(SailPath directory, string typed)
    {
        IReadOnlyList<string> names = store.GetNames(directory);
        return names.FirstOrDefault(name => name.Equals(typed, StringComparison.Ordinal))
            ?? names.FirstOrDefault(name => name.Equals(typed, StringComparison.OrdinalIgnoreCase));
    }

    private FileEntry Describe(SailPath path)
    {
        bool isDirectory = store.DirectoryExists(path);
        return new FileEntry(path, isDirectory, isDirectory ? 0 : store.GetFileSize(path), catalog.Get(path, isDirectory));
    }

    private void Require(Identity identity, SailPath path, Access access)
    {
        if (access.HasFlag(Access.Write) && store.Volumes.Find(path) is { IsReadOnly: true } volume)
        {
            throw new UnauthorizedAccessException($"{volume.Path} can only be read.");
        }

        if (!catalog.Get(path, store.DirectoryExists(path)).Allows(identity, access))
        {
            throw Denied(path);
        }
    }

    /// <summary>Creating, renaming and deleting change the directory, not the file.</summary>
    private void RequireChange(Identity identity, SailPath directory)
    {
        if (directory.IsWithin(s_system))
        {
            throw new UnauthorizedAccessException($"{directory} belongs to the system.");
        }

        if (directory == VolumeTable.Directory)
        {
            throw new UnauthorizedAccessException($"{directory} is for sticks and discs only.");
        }

        Require(identity, directory, Access.Write | Access.Enter);
    }

    private void RequireChangeInside(Identity identity, SailPath directory)
    {
        Require(identity, directory, Access.Read | Access.Write | Access.Enter);
        foreach (string name in store.GetNames(directory))
        {
            SailPath child = directory.Combine(name);
            if (store.DirectoryExists(child))
            {
                RequireChangeInside(identity, child);
            }
        }
    }

    private void RequireDirectory(SailPath path)
    {
        if (!store.DirectoryExists(path))
        {
            throw new DirectoryNotFoundException($"{path} is not a directory.");
        }
    }

    private void RequireFile(SailPath path)
    {
        if (store.DirectoryExists(path))
        {
            throw new IOException($"{path} is a directory.");
        }
    }
}
