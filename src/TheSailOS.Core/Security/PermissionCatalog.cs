using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Security;

/// <summary>
/// Remembers owners and permissions, which FAT cannot store. Only differences are kept: anything without a
/// record of its own inherits from the nearest directory that has one, so nothing is ever without an owner.
/// Paths must be canonical, spelled as on the disk.
/// </summary>
public sealed class PermissionCatalog
{
    public static readonly SailPath DatabasePath = SailPath.Parse("/System/permissions.db");

    private static readonly SailPath s_system = SailPath.Parse("/System");
    private static readonly SailPath s_home = SailPath.Parse("/Home");

    /// <summary>Part of the program, not of the file: losing the file must not open the system.</summary>
    private static readonly Dictionary<string, Ownership> s_builtIn = new(StringComparer.OrdinalIgnoreCase)
    {
        [SailPath.Root.Value] = SystemOwned("755"),
        [s_system.Value] = SystemOwned("700"),
        [s_home.Value] = SystemOwned("755"),
        [VolumeTable.Directory.Value] = SystemOwned("755"),
    };

    private readonly VolumeTable _volumes;
    private readonly RecordFile _file;
    private readonly Dictionary<string, Ownership> _records = new(StringComparer.Ordinal);

    public PermissionCatalog(DiskStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _volumes = store.Volumes;
        _file = new RecordFile(store, DatabasePath, "permissions 1");
        foreach (string[] fields in _file.Load() ?? [])
        {
            if (fields.Length == 4 && PermissionSet.TryParse(fields[3], out PermissionSet permissions))
            {
                _records[fields[0]] = new Ownership(fields[1], fields[2], permissions);
            }
        }
    }

    /// <summary>The owner and permissions in force, its own or inherited.</summary>
    public Ownership Get(SailPath path, bool isDirectory)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (_volumes.Find(path) is { Ownership: var ownership })
        {
            // Files from elsewhere are no commands here.
            return isDirectory ? ownership : ownership with { Permissions = ownership.Permissions.WithoutEnter() };
        }

        for (SailPath current = path; ; current = current.Parent)
        {
            if (s_builtIn.TryGetValue(current.Value, out Ownership? found) || _records.TryGetValue(current.Value, out found))
            {
                bool isInherited = current != path;
                return isInherited && !isDirectory
                    ? found with { Permissions = found.Permissions.WithoutEnter() }
                    : found;
            }
        }
    }

    public void Set(SailPath path, Ownership ownership, bool isDirectory)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (s_builtIn.ContainsKey(path.Value) || path.IsWithin(s_system) || VolumeTable.Contains(path))
        {
            throw new UnauthorizedAccessException($"The permissions of {path} are fixed.");
        }

        if (SetWithoutSaving(path, ownership, isDirectory))
        {
            Save();
        }
    }

    /// <summary>Records who created something in a directory. The permissions come from the directory.</summary>
    public void SetCreator(SailPath path, Identity creator, bool isDirectory)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(creator);

        if (VolumeTable.Contains(path))
        {
            return;
        }

        Ownership inherited = Get(path.Parent, isDirectory: true);
        PermissionSet permissions = isDirectory ? inherited.Permissions : inherited.Permissions.WithoutEnter();
        Set(path, inherited with { Owner = creator.Name, Permissions = permissions }, isDirectory);
    }

    /// <summary>Forgets a deleted path and everything below it, so that a new file never gets an old owner.</summary>
    public void Remove(SailPath path)
    {
        string[] affected = [.. KeysWithin(path)];
        foreach (string key in affected)
        {
            _records.Remove(key);
        }

        if (affected.Length > 0)
        {
            Save();
        }
    }

    /// <summary>Moves the records along with a file or directory. The owner does not change.</summary>
    public void Move(SailPath source, SailPath destination, bool isDirectory)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        if (VolumeTable.Contains(source))
        {
            return;
        }

        Ownership ownership = Get(source, isDirectory);
        foreach (string key in KeysWithin(source).ToArray())
        {
            Ownership record = _records[key];
            _records.Remove(key);
            _records[destination.Value + key[source.Value.Length..]] = record;
        }

        SetWithoutSaving(destination, ownership, isDirectory);
        Save();
    }

    /// <summary>Gives everything one user owns to another, when an account is renamed or deleted.</summary>
    public void ReplaceOwner(string owner, string newOwner)
    {
        _volumes.ReplaceOwner(owner, newOwner);
        foreach ((string key, Ownership record) in _records.ToArray())
        {
            if (record.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase))
            {
                _records[key] = record with { Owner = newOwner };
            }
        }

        Save();
    }

    private static Ownership SystemOwned(string permissions) =>
        new(Identity.SystemName, Identity.AdministratorsGroup, PermissionSet.Parse(permissions));

    private IEnumerable<string> KeysWithin(SailPath path) =>
        _records.Keys.Where(key => key == path.Value || key.StartsWith(path.Value + "/", StringComparison.Ordinal));

    /// <returns>Whether anything changed.</returns>
    private bool SetWithoutSaving(SailPath path, Ownership ownership, bool isDirectory)
    {
        bool hadRecord = _records.Remove(path.Value, out Ownership? previous);
        if (Get(path, isDirectory) == ownership)
        {
            return hadRecord;
        }

        _records[path.Value] = ownership;
        return previous != ownership;
    }

    private void Save() =>
        _file.Save(_records
            .OrderBy(record => record.Key, StringComparer.Ordinal)
            .Select(record => new[] { record.Key, record.Value.Owner, record.Value.Group, record.Value.Permissions.ToString() }));
}
