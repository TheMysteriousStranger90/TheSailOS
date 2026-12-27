using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.History;

/// <summary>
/// The files as they were right before a step. It begins with the files of today and takes the later steps back in
/// thought, one after the other. Only the directories in which something has changed are held in memory.
/// </summary>
/// <remarks>Made and used while holding <see cref="DiskStore.SyncRoot"/>, because it looks at the disk all the time.</remarks>
internal sealed class PastVolume
{
    private readonly DiskStore _store;
    private readonly PermissionCatalog _catalog;
    private readonly Node _root;

    /// <param name="store">The disk.</param>
    /// <param name="catalog">Who may do what today.</param>
    /// <param name="laterSteps">All steps from the moment on, the oldest first.</param>
    public PastVolume(DiskStore store, PermissionCatalog catalog, IEnumerable<HistoryStep> laterSteps)
    {
        _store = store;
        _catalog = catalog;
        _root = new Node { Current = SailPath.Root, IsDirectory = true };
        foreach (HistoryStep step in laterSteps.Reverse())
        {
            foreach (HistoryChange change in step.Changes.Reverse())
            {
                TakeBack(change);
            }
        }
    }

    /// <exception cref="FileNotFoundException">It did not exist then.</exception>
    /// <exception cref="UnauthorizedAccessException">The user might not see it.</exception>
    public PastEntry GetEntry(Identity identity, SailPath path) => Describe(path, Find(identity, path));

    /// <summary>What was in a directory, sorted like today.</summary>
    public IReadOnlyList<PastEntry> List(Identity identity, SailPath directory)
    {
        Node node = Find(identity, directory);
        if (!node.IsDirectory)
        {
            throw new DirectoryNotFoundException($"{directory} was not a directory.");
        }

        Require(identity, node, directory, Access.Read);
        return
        [
            .. Children(node)
                .Select(child => Describe(directory.Combine(child.Key), child.Value))
                .OrderByDescending(entry => entry.IsDirectory)
                .ThenBy(entry => entry.Path.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>Where the contents of a file are, after a look at the rights: those of then and, if it still exists, those of today.</summary>
    public (PastContents Contents, Ownership? Ownership) GetContents(Identity identity, SailPath path)
    {
        Node node = Find(identity, path);
        if (node.IsDirectory)
        {
            throw new IOException($"{path} was a directory.");
        }

        Require(identity, node, path, Access.Read);
        if (_store.FileExists(path) && !_catalog.Get(path, isDirectory: false).Allows(identity, Access.Read))
        {
            throw Denied(path);
        }

        return (ContentsOf(node), node.Ownership);
    }

    /// <summary>The files in a directory and below it that somebody might read, with the directories they were in.</summary>
    public IReadOnlyList<PastEntry> Walk(Identity identity, SailPath path)
    {
        PastEntry entry = GetEntry(identity, path);
        if (!entry.IsDirectory)
        {
            return [entry];
        }

        // Whoever asks for a closed directory has to be told; one somewhere below is left out.
        IReadOnlyList<PastEntry> children = List(identity, path);
        return [entry, .. children.SelectMany(WalkChild)];

        IEnumerable<PastEntry> WalkChild(PastEntry child)
        {
            try
            {
                return Walk(identity, child.Path);
            }
            catch (UnauthorizedAccessException)
            {
                return [child];
            }
        }
    }

    private static UnauthorizedAccessException Denied(SailPath path) => new($"Access to {path} is denied.");

    private static PastContents ContentsOf(Node node) => node.Contents ?? new PastContents(node.Current, "", long.MaxValue);

    private void TakeBack(HistoryChange change)
    {
        switch (change.Kind)
        {
            case ChangeKind.Create:
                Take(change.Path);
                break;

            case ChangeKind.Write or ChangeKind.Delete:
                Put(change.Path, new Node { Contents = new PastContents(null, change.Hash, change.Size), Ownership = change.Ownership });
                break;

            case ChangeKind.Append when FindForChange(change.Path) is { IsDirectory: false } file:
                Put(change.Path, new Node { Contents = ContentsOf(file) with { Size = change.Size, Checksum = change.Detail }, Ownership = change.Ownership });
                break;

            case ChangeKind.DeleteDirectory:
                // What was in it is already there: it was deleted after its directory.
                if (FindForChange(change.Path) is { IsDirectory: true } directory)
                {
                    directory.Ownership = change.Ownership;
                }
                else
                {
                    Put(change.Path, new Node { IsDirectory = true, Children = CreateChildren(), Ownership = change.Ownership });
                }

                break;

            case ChangeKind.Move:
                // Deleted from the trash meanwhile: then only the name is left.
                Put(change.Path, Take(SailPath.Parse(change.Detail)) ?? new Node { Contents = new PastContents(null, "", 0) });
                break;
        }
    }

    private static Dictionary<string, Node> CreateChildren() => new(StringComparer.OrdinalIgnoreCase);

    /// <summary>What is in a directory. That of today is read from the disk when somebody asks for the first time.</summary>
    private Dictionary<string, Node> Children(Node node)
    {
        if (node.Children is null)
        {
            node.Children = CreateChildren();
            if (node.Current is { } current)
            {
                foreach (string name in _store.GetNames(current))
                {
                    SailPath path = current.Combine(name);
                    node.Children[name] = new Node { Current = path, IsDirectory = _store.DirectoryExists(path) };
                }
            }
        }

        return node.Children;
    }

    private Node? FindForChange(SailPath path)
    {
        Node? node = _root;
        foreach (string name in path.Segments)
        {
            if (node is not { IsDirectory: true } || !Children(node).TryGetValue(name, out node))
            {
                return null;
            }
        }

        return node;
    }

    private Node? Take(SailPath path)
    {
        if (path.IsRoot || FindForChange(path.Parent) is not { IsDirectory: true } parent)
        {
            return null;
        }

        return Children(parent).Remove(path.Name, out Node? node) ? node : null;
    }

    private void Put(SailPath path, Node node)
    {
        Node parent = _root;
        foreach (string name in path.Parent.Segments)
        {
            Dictionary<string, Node> children = Children(parent);
            if (!children.TryGetValue(name, out Node? next) || !next.IsDirectory)
            {
                next = new Node { IsDirectory = true, Children = CreateChildren() };
                children[name] = next;
            }

            parent = next;
        }

        // The spelling may be another one now.
        Children(parent).Remove(path.Name);
        Children(parent)[path.Name] = node;
    }

    private Node Find(Identity identity, SailPath path)
    {
        Node node = _root;
        SailPath current = SailPath.Root;
        foreach (string name in path.Segments)
        {
            if (!node.IsDirectory)
            {
                throw new DirectoryNotFoundException($"{current} was not a directory.");
            }

            Require(identity, node, current, Access.Enter);
            current = current.Combine(name);
            node = Children(node).GetValueOrDefault(name) ?? throw new FileNotFoundException($"{current} did not exist then.");
        }

        return node;
    }

    /// <summary>The rights of then. A directory whose rights are not known counts as it does today.</summary>
    private void Require(Identity identity, Node node, SailPath path, Access access)
    {
        Ownership ownership = node.Ownership ?? _catalog.Get(node.Current ?? path, node.IsDirectory);
        if (!ownership.Allows(identity, access))
        {
            throw Denied(path);
        }
    }

    private PastEntry Describe(SailPath path, Node node)
    {
        if (node.IsDirectory)
        {
            return new PastEntry(path, true, 0, _store.DirectoryExists(path) ? PastState.Same : PastState.Gone, IsLost: false);
        }

        PastContents contents = ContentsOf(node);
        bool isUntouched = node.Contents is null && node.Current == path;
        long size = contents.Current is { } current ? Math.Min(contents.Size, _store.GetFileSize(current)) : contents.Size;
        PastState state = isUntouched ? PastState.Same : _store.FileExists(path) ? PastState.Changed : PastState.Gone;
        return new PastEntry(path, false, size, state, contents.IsLost);
    }

    private sealed class Node
    {
        /// <summary>The place on the disk that still is what it was, if there is one.</summary>
        public SailPath? Current { get; init; }

        public bool IsDirectory { get; init; }

        /// <summary>The contents of a file, if they are not those of <see cref="Current"/>.</summary>
        public PastContents? Contents { get; init; }

        public Dictionary<string, Node>? Children { get; set; }

        /// <summary>The rights of then, if they are known.</summary>
        public Ownership? Ownership { get; set; }
    }
}
