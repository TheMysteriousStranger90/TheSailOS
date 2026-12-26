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
public sealed class FileService(DiskStore store, PermissionCatalog catalog)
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
                store.WriteAllBytes(file, contents);
            }
            else
            {
                RequireChange(identity, file.Parent);
                store.WriteAllBytes(file, contents);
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
            CopyTree(identity, from, to);
            return to;
        }
    }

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

            bool isDirectory = store.DirectoryExists(from);
            store.Move(from, to);
            catalog.Move(from, to, isDirectory);
            return to;
        }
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

    private static UnauthorizedAccessException Denied(SailPath path) => new($"Access to {path} is denied.");

    private static bool IsProtected(SailPath path) =>
        path.IsRoot || path.IsWithin(s_system) || path.Value.Equals(s_home.Value, StringComparison.OrdinalIgnoreCase);

    /// <summary>The directories the system relies on stay where they are, whoever asks.</summary>
    private static void RequireMovable(SailPath path)
    {
        if (IsProtected(path))
        {
            throw new UnauthorizedAccessException($"{path} belongs to the system.");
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
