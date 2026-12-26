using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Storage;

/// <summary>
/// Sticks and discs. Nothing is opened by itself: who sits at the machine opens a volume, and then it is theirs, as if it
/// were a directory only they may enter. Only discs can be read by everybody.
/// </summary>
public sealed class VolumeManager(SailSystem system, IDiskControl disks, SessionTable sessions)
{
    private const int MaximumName = 32;

    private volatile VolumeEntry[] _entries = [];

    /// <summary>The stick that is just being erased.</summary>
    private volatile string? _formatted;

    /// <summary>All that are in the machine. It may be read at any time without waiting for a disk.</summary>
    public IReadOnlyList<VolumeEntry> Entries => _entries;

    public VolumeEntry? Find(string name) => Array.Find(_entries, entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || entry.Media.Id.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Lets a user in. If it is already open for them, nothing happens.</summary>
    /// <exception cref="UnauthorizedAccessException">It belongs to somebody else, or the user is not at the machine.</exception>
    /// <exception cref="IOException">It is gone or cannot be read.</exception>
    public VolumeEntry Open(Identity identity, string name)
    {
        ArgumentNullException.ThrowIfNull(identity);

        lock (system.Store.SyncRoot)
        {
            VolumeEntry entry = Get(name);
            if (system.Store.Volumes.Find(entry.Path) is { } open)
            {
                return open.Ownership.Allows(identity, Access.Read) ? entry : throw new UnauthorizedAccessException($"{entry.Name} is open for {open.Ownership.Owner}.");
            }

            if (!identity.IsAdministrator && !IsAtMachine(identity.Name))
            {
                throw new UnauthorizedAccessException($"Only somebody at the machine can open {entry.Name}.");
            }

            if (_formatted is not null && entry.Media.Id.StartsWith(_formatted, StringComparison.Ordinal))
            {
                throw new IOException($"{entry.Name} is just being erased.");
            }

            if (!entry.IsReadable)
            {
                throw new IOException($"{entry.Name} has a format that TheSailOS does not know. It reads FAT, ext2 and CDs.");
            }

            VolumeMount mount = disks.Mount(entry.Media, entry.Format);
            var ownership = new Ownership(identity.Name, Identity.AdministratorsGroup, PermissionSet.Parse(entry.Media.Kind == MediaKind.Disc ? "755" : "700"));
            var volume = new MountedVolume(entry.Path, mount, ownership);
            system.Store.Volumes.Add(volume);
            system.Log.Write(EventLevel.Info, identity.Name, $"{Describe(entry)} opened");
            return Replace(entry, entry with { Mounted = volume });
        }
    }

    /// <summary>Writes everything and lets go, so that it can be taken out.</summary>
    /// <exception cref="UnauthorizedAccessException">It belongs to somebody else.</exception>
    /// <exception cref="IOException">It is not there, or the last changes could not be written.</exception>
    public void Eject(Identity identity, string name)
    {
        ArgumentNullException.ThrowIfNull(identity);

        lock (system.Store.SyncRoot)
        {
            VolumeEntry entry = Get(name);
            if (system.Store.Volumes.Find(entry.Path) is { } volume)
            {
                if (!identity.IsAdministrator && !identity.Is(volume.Ownership.Owner))
                {
                    throw new UnauthorizedAccessException($"{entry.Name} is open for {volume.Ownership.Owner}.");
                }

                if (system.Transfers.Uses(entry.Path))
                {
                    throw new IOException($"{entry.Name} is in use: files are still being copied.");
                }

                Close(entry, volume, identity.Name);
            }
        }
    }

    /// <returns>Why a stick cannot be erased by this user, or <see langword="null"/>.</returns>
    public string? FindFormatProblem(Identity identity, string disk)
    {
        ArgumentNullException.ThrowIfNull(identity);

        return !identity.IsAdministrator && !IsAtMachine(identity.Name) ? "only somebody at the machine can do that" : disks.FindFormatProblem(disk);
    }

    /// <summary>Erases a stick. Whoever calls it has asked for its name again.</summary>
    /// <exception cref="InvalidOperationException">It is open, or it is no stick.</exception>
    /// <exception cref="IOException">It was taken out, or cannot be written to.</exception>
    public void Format(Identity identity, string disk, MediaFormat format, string label)
    {
        ArgumentNullException.ThrowIfNull(identity);

        lock (system.Store.SyncRoot)
        {
            if (FindFormatProblem(identity, disk) is { } problem)
            {
                throw new InvalidOperationException($"{disk} cannot be formatted: {problem}.");
            }

            if (_formatted is not null)
            {
                throw new InvalidOperationException($"{_formatted} is just being erased.");
            }

            _formatted = disk;
        }

        try
        {
            // It may take a while, and nobody can open the stick meanwhile. The other disks go on working.
            disks.Format(disk, format, VolumeLabel.ToLabel(label, format));
            system.Log.Write(EventLevel.Warning, identity.Name, $"Stick {disk} erased and formatted");
        }
        finally
        {
            lock (system.Store.SyncRoot)
            {
                _formatted = null;
            }

            Refresh();
        }
    }

    /// <summary>Looks what has come and gone. Called again and again; without a change it touches no disk.</summary>
    internal void Refresh()
    {
        if (_formatted is not null)
        {
            // What is on the stick now is neither the old nor the new.
            return;
        }

        IReadOnlyList<MediaInfo> media = disks.GetMedia();
        VolumeEntry[] known = _entries;
        if (!media.Select(static item => item.Handle).SequenceEqual(known.Select(static entry => entry.Media.Handle)))
        {
            lock (system.Store.SyncRoot)
            {
                Update(media);
            }
        }

        foreach (VolumeEntry entry in _entries)
        {
            // The account may have another name now. And the next user must find the volume closed.
            MountedVolume? volume = system.Store.Volumes.Find(entry.Path);
            if (volume != entry.Mounted || (volume is not null && !IsAtMachine(volume.Ownership.Owner)))
            {
                lock (system.Store.SyncRoot)
                {
                    if (Array.IndexOf(_entries, entry) < 0)
                    {
                        continue;
                    }

                    if (volume is not null && !IsAtMachine(volume.Ownership.Owner))
                    {
                        // A copy that is still going on ends soon, and the next look closes it.
                        if (!system.Transfers.Uses(entry.Path))
                        {
                            CloseQuietly(entry, volume);
                        }
                    }
                    else
                    {
                        Replace(entry, entry with { Mounted = volume });
                    }
                }
            }
        }
    }

    private static string Describe(VolumeEntry entry) => $"{(entry.Media.Kind == MediaKind.Disc ? "CD" : "USB")} {entry.Name}";

    private bool IsAtMachine(string userName) =>
        sessions.Entries.Any(entry => entry.Session.IsActive && entry.Session.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase));

    private VolumeEntry Get(string name) => Find(name) ?? throw new FileNotFoundException($"There is no stick or disc '{name}'.");

    private void Update(IReadOnlyList<MediaInfo> media)
    {
        var entries = new List<VolumeEntry>();
        var arrived = new List<VolumeEntry>();
        foreach (VolumeEntry gone in _entries.Where(entry => !media.Any(item => ReferenceEquals(item.Handle, entry.Media.Handle))))
        {
            if (system.Store.Volumes.Find(gone.Path) is { } volume)
            {
                // Nothing can be written any more. What was being written is lost, as with every system.
                system.Store.Volumes.Remove(volume);
                system.Log.Write(EventLevel.Warning, volume.Ownership.Owner, $"{Describe(gone)} removed without being ejected");
                foreach (SessionEntry session in sessions.Entries.Where(session => !session.Session.ShowsDesktop))
                {
                    session.Session.Messages.Enqueue($"{gone.Name} was removed without 'eject'. Files on it may be damaged.");
                }
            }
        }

        foreach (MediaInfo item in media)
        {
            if (Array.Find(_entries, entry => ReferenceEquals(entry.Media.Handle, item.Handle)) is { } known)
            {
                entries.Add(known);
                continue;
            }

            (MediaFormat format, string label) = Identify(item);
            var entry = new VolumeEntry(item, format, FindName(VolumeLabel.ToName(label, item.Kind), entries), Mounted: null);
            entries.Add(entry);
            arrived.Add(entry);
        }

        _entries = [.. entries];
        foreach (VolumeEntry entry in arrived)
        {
            system.Log.Write(EventLevel.Info, Identity.SystemName, $"{Describe(entry)} is in the machine");
            foreach (SessionEntry session in sessions.Entries.Where(session => !session.Session.ShowsDesktop))
            {
                session.Session.Messages.Enqueue(entry.IsReadable ? $"{Describe(entry)}: 'mount {entry.Name}' opens it." : $"{Describe(entry)} has an unknown format.");
            }
        }
    }

    private (MediaFormat Format, string Label) Identify(MediaInfo media)
    {
        try
        {
            return VolumeLabel.Read(media.SectorSize, (sector, count) => disks.Read(media, sector, count));
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or ArgumentException or IndexOutOfRangeException)
        {
            // It was taken out again, or what stands there makes no sense.
            return (MediaFormat.Unknown, "");
        }
    }

    private static string FindName(string name, List<VolumeEntry> taken)
    {
        if (name.Length > MaximumName)
        {
            name = name[..MaximumName].TrimEnd('.', ' ');
        }

        string candidate = name;
        for (int number = 2; taken.Any(entry => entry.Name.Equals(candidate, StringComparison.OrdinalIgnoreCase)); number++)
        {
            candidate = $"{name} ({number})";
        }

        return candidate;
    }

    private void Close(VolumeEntry entry, MountedVolume volume, string userName)
    {
        // Whatever happens while it writes: afterwards nobody may use it any more.
        system.Store.Volumes.Remove(volume);
        Replace(entry, entry with { Mounted = null });
        disks.Unmount(volume.RootDirectory);
        system.Log.Write(EventLevel.Info, userName, $"{Describe(entry)} ejected");
    }

    private void CloseQuietly(VolumeEntry entry, MountedVolume volume)
    {
        try
        {
            Close(entry, volume, Identity.SystemName);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            system.Log.Write(EventLevel.Error, volume.Ownership.Owner, $"{Describe(entry)} could not be written completely");
        }
    }

    private VolumeEntry Replace(VolumeEntry old, VolumeEntry entry)
    {
        _entries = [.. _entries.Select(other => ReferenceEquals(other, old) ? entry : other)];
        return entry;
    }
}
