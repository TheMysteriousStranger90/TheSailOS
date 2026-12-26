using TheSailOS.Core.Security;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.History;

/// <summary>
/// Goes back in time for a user: takes steps back, shows how files were, and brings them back. Whatever it changes goes
/// through <see cref="FileService"/> with the rights of the user and is a step itself, so it can be taken back too.
/// </summary>
public sealed class TimeMachine(DiskStore store, PermissionCatalog catalog, FileService files, FileHistory history, SystemSettings settings)
{
    /// <summary>What belongs to the machine and not to a decision of somebody.</summary>
    internal static readonly string[] SettingsWithoutHistory = ["time.correction-seconds", "sound.volume", "sound.effects-volume"];

    /// <summary>The moment after the last step.</summary>
    public const int Now = int.MaxValue;

    public HistoryUsage Usage => history.Usage;

    /// <summary>Rises with every change of the history.</summary>
    public int Revision => history.Revision;

    /// <summary>What a user has done, for administrators what everybody has done, and the snapshots of the system. The oldest first.</summary>
    public IReadOnlyList<HistoryStep> GetSteps(Identity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return [.. history.Steps.Where(step => identity.IsAdministrator || identity.Is(step.User) || (step.IsSnapshot && step.User == Identity.SystemName))];
    }

    /// <summary>Marks this moment, to find it again.</summary>
    public HistoryStep Snapshot(Identity identity, string name)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return history.NoteSnapshot(identity.Name, name);
    }

    /// <summary>The step that was the first after a time: the moment before it is what the user means.</summary>
    /// <returns>Its number, or <see cref="Now"/> if nothing has changed since.</returns>
    public int FindMoment(DateTimeOffset time) => history.Steps.FirstOrDefault(step => step.Time > time)?.Id ?? Now;

    /// <summary>Takes back the last step of a user that is still in force.</summary>
    /// <param name="identity">The user.</param>
    /// <param name="isWanted">Leaves out steps that the user does not think of, or <see langword="null"/> for all.</param>
    /// <returns>The step, or <see langword="null"/> if there is none.</returns>
    /// <exception cref="IOException">Something in between makes it impossible.</exception>
    public HistoryStep? Undo(Identity identity, Func<HistoryStep, bool>? isWanted = null)
    {
        lock (store.SyncRoot)
        {
            HistoryStep? last = Own(identity).LastOrDefault(step => step is { Kind: StepKind.Normal or StepKind.Restore, IsUndone: false, IsSnapshot: false } && isWanted?.Invoke(step) != false);
            if (last is not null)
            {
                TakeBack(identity, last, StepKind.Undo);
            }

            return last;
        }
    }

    /// <summary>Does again what was taken back last, unless the user has done something else since.</summary>
    /// <returns>The step that is in force again, or <see langword="null"/>.</returns>
    public HistoryStep? Redo(Identity identity)
    {
        lock (store.SyncRoot)
        {
            HistoryStep? undo = Own(identity).Reverse().Where(step => !step.IsSnapshot)
                .TakeWhile(step => step.Kind is StepKind.Undo or StepKind.Redo)
                .FirstOrDefault(step => step is { Kind: StepKind.Undo, IsUndone: false });
            if (undo is null)
            {
                return null;
            }

            TakeBack(identity, undo, StepKind.Redo);
            return history.Steps.FirstOrDefault(step => step.Id == undo.Reference);
        }
    }

    /// <summary>Takes back one step, whatever has happened since.</summary>
    /// <returns>The step.</returns>
    public HistoryStep TakeBack(Identity identity, int stepId)
    {
        ArgumentNullException.ThrowIfNull(identity);
        lock (store.SyncRoot)
        {
            HistoryStep step = GetSteps(identity).FirstOrDefault(step => step.Id == stepId) ?? throw new ArgumentException($"There is no step {stepId}.");
            if (step.IsSnapshot || step.IsUndone)
            {
                throw new ArgumentException(step.IsSnapshot ? "A snapshot has changed nothing." : $"Step {stepId} was already taken back.");
            }

            TakeBack(identity, step, StepKind.Undo);
            return step;
        }
    }

    /// <summary>What was in a directory right before a step.</summary>
    public IReadOnlyList<PastEntry> List(Identity identity, SailPath directory, int moment)
    {
        lock (store.SyncRoot)
        {
            return CreateVolume(moment).List(identity, directory);
        }
    }

    /// <summary>A file or directory right before a step.</summary>
    public PastEntry GetEntry(Identity identity, SailPath path, int moment)
    {
        lock (store.SyncRoot)
        {
            return CreateVolume(moment).GetEntry(identity, path);
        }
    }

    /// <summary>The contents of a file right before a step.</summary>
    /// <exception cref="IOException">They were not kept.</exception>
    public byte[] Read(Identity identity, SailPath path, int moment)
    {
        lock (store.SyncRoot)
        {
            return Read(CreateVolume(moment).GetContents(identity, path).Contents);
        }
    }

    /// <summary>The contents of a version.</summary>
    /// <exception cref="IOException">They were not kept.</exception>
    public byte[] Read(Identity identity, FileVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return Read(identity, version.Path, version.StepId);
    }

    /// <summary>Gives a file the contents of one of its versions. It keeps the name it has now.</summary>
    /// <returns>Whether something has changed.</returns>
    public bool Restore(Identity identity, SailPath path, FileVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        lock (store.SyncRoot)
        {
            (PastContents contents, Ownership? ownership) = CreateVolume(version.StepId).GetContents(identity, version.Path);
            byte[] bytes = Read(contents);
            bool isChanged = false;
            files.InOneStep(identity, StepKind.Restore, 0, () => isChanged = Write(identity, path, bytes, ownership));
            return isChanged;
        }
    }

    /// <summary>The earlier contents of a file, the newest first. A file that was renamed keeps its versions; a deleted one has them too.</summary>
    public IReadOnlyList<FileVersion> GetVersions(Identity identity, SailPath path)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(path);

        lock (store.SyncRoot)
        {
            if (store.FileExists(path))
            {
                // The rights of today count too.
                path = files.GetEntry(identity, path).Path;
                RequireReadable(identity, path, catalog.Get(path, isDirectory: false));
            }
            else
            {
                RequireEnterable(identity, path);
            }

            var versions = new List<FileVersion>();
            SailPath current = path;
            foreach (HistoryStep step in history.Steps.Reverse())
            {
                foreach (HistoryChange change in step.Changes.Reverse().Where(change => change.IsAboutFiles))
                {
                    if (change.Kind == ChangeKind.Move)
                    {
                        SailPath target = SailPath.Parse(change.Detail);
                        if (current.IsWithin(target))
                        {
                            current = SailPath.Parse(change.Subject + current.Value[target.Value.Length..]);
                        }
                        else if (current.IsWithin(change.Path))
                        {
                            // Whatever had this name before is somewhere else now.
                            return versions;
                        }
                    }
                    else if (change.Kind == ChangeKind.Create && current.IsWithin(change.Path))
                    {
                        SetStart(versions, step.Time);
                    }
                    else if (change.Path == current && change.Kind is ChangeKind.Write or ChangeKind.Append or ChangeKind.Delete)
                    {
                        RequireReadable(identity, current, change.Ownership);
                        SetStart(versions, step.Time);
                        versions.Add(new FileVersion(versions.Count + 1, current, step.Id, null, step.Time, step.User, change.Size, change.IsLost));
                    }
                }
            }

            return versions;
        }

        // The last version found was written by the step before it, which is only known now.
        static void SetStart(List<FileVersion> versions, DateTimeOffset time)
        {
            if (versions is [.., { Since: null } last])
            {
                versions[^1] = last with { Since = time };
            }
        }
    }

    /// <summary>
    /// Brings a file, or a directory with everything that was in it, back to the state right before a step. Files that did
    /// not exist then stay as they are.
    /// </summary>
    /// <returns>How many files were changed.</returns>
    public int Restore(Identity identity, SailPath path, int moment)
    {
        ArgumentNullException.ThrowIfNull(identity);
        lock (store.SyncRoot)
        {
            PastVolume volume = CreateVolume(moment);
            IReadOnlyList<PastEntry> entries = volume.Walk(identity, path);

            // Everything is read before anything is written: what is missing must be known at once.
            // What is still on the disk under another name may be overwritten on the way, so it is read now.
            var contents = new List<(PastEntry Entry, Func<byte[]> Read, Ownership? Ownership)>();
            foreach (PastEntry entry in entries.Where(entry => entry is { IsDirectory: false, State: not PastState.Same }))
            {
                (PastContents found, Ownership? ownership) = volume.GetContents(identity, entry.Path);
                if (found.IsLost && !entries[0].IsDirectory)
                {
                    throw new IOException($"The contents of {entry.Path} were not kept.");
                }

                if (!found.IsLost)
                {
                    byte[]? current = found.Current is null ? null : Read(found);
                    contents.Add((entry, () => current ?? Read(found), ownership));
                }
            }

            int count = 0;
            files.InOneStep(identity, StepKind.Restore, 0, () =>
            {
                foreach (PastEntry directory in entries.Where(entry => entry.IsDirectory))
                {
                    EnsureDirectory(identity, directory.Path);
                }

                foreach ((PastEntry entry, Func<byte[]> read, Ownership? ownership) in contents)
                {
                    count += Write(identity, entry.Path, read(), ownership) ? 1 : 0;
                }
            });
            return count;
        }
    }

    /// <summary>The settings of the system that had another value right before a step.</summary>
    public IReadOnlyDictionary<string, int> GetSettings(int moment)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (HistoryChange change in history.Steps.Where(step => step.Id >= moment).Reverse()
            .SelectMany(step => step.Changes.Reverse()).Where(change => change.Kind == ChangeKind.Setting))
        {
            if (int.TryParse(change.Detail, out int value))
            {
                result[change.Subject] = value;
            }
        }

        return result.Where(pair => IsKnown(pair.Key) && settings[pair.Key] != pair.Value).ToDictionary();

        static bool IsKnown(string name) => SystemSettings.Definitions.Any(definition => definition.Name == name);
    }

    /// <summary>Gives the settings of the system the values they had right before a step.</summary>
    /// <returns>How many have changed.</returns>
    public int RestoreSettings(Identity administrator, int moment)
    {
        ArgumentNullException.ThrowIfNull(administrator);
        RequireAdministrator(administrator);
        lock (store.SyncRoot)
        {
            IReadOnlyDictionary<string, int> old = GetSettings(moment);
            files.InOneStep(administrator, StepKind.Restore, 0, () =>
            {
                foreach ((string name, int value) in old)
                {
                    settings.Set(name, value, administrator.Name);
                }
            });
            return old.Count;
        }
    }

    /// <summary>Deletes all earlier versions of a file, or of everything in a directory, for good.</summary>
    /// <returns>The path as it is spelled on the disk.</returns>
    public SailPath Forget(Identity identity, SailPath path)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(path);
        lock (store.SyncRoot)
        {
            // Whoever may change the directory of a file may also delete it. In the own home nothing has to be left of it.
            if (!identity.IsAdministrator && !path.IsWithin(UserDirectory.HomeOf(identity.Name)))
            {
                files.RequireWritable(identity, path);
            }

            history.Forget(path);
            return path;
        }
    }

    private static void RequireAdministrator(Identity identity)
    {
        if (!identity.IsAdministrator)
        {
            throw new UnauthorizedAccessException("Only an administrator may change the settings of the system.");
        }
    }

    private static void RequireReadable(Identity identity, SailPath path, Ownership? ownership)
    {
        if (ownership?.Allows(identity, Access.Read) == false)
        {
            throw new UnauthorizedAccessException($"Access to {path} is denied.");
        }
    }

    /// <summary>What is gone must not be visible to those who could not enter its directory.</summary>
    private void RequireEnterable(Identity identity, SailPath path)
    {
        SailPath directory = path.Parent;
        while (!store.DirectoryExists(directory))
        {
            directory = directory.Parent;
        }

        files.Enter(identity, directory);
    }

    private IEnumerable<HistoryStep> Own(Identity identity) => history.Steps.Where(step => identity.Is(step.User));

    private PastVolume CreateVolume(int moment) => new(store, catalog, history.Steps.Where(step => step.Id >= moment));

    private byte[] Read(PastContents contents)
    {
        byte[] bytes = contents.Current is { } current ? store.ReadAllBytes(current) : history.Read(contents.Hash);
        return Shorten(bytes, contents.Size, contents.Checksum);
    }

    /// <summary>What a file was before something was added to it.</summary>
    /// <exception cref="IOException">It was changed while nobody was looking, for example with the history switched off.</exception>
    private static byte[] Shorten(byte[] contents, long size, string checksum)
    {
        byte[] old = contents.Length > size ? contents[..(int)size] : contents;
        return checksum.Length == 0 || FileHistory.HashOf(old) == checksum ? old : throw new IOException("This version was not kept.");
    }

    private void TakeBack(Identity identity, HistoryStep step, StepKind kind)
    {
        if (step.Changes.FirstOrDefault(change => change.IsLost) is { } lost)
        {
            throw new IOException($"The contents of {lost.Subject} were not kept.");
        }

        files.InOneStep(identity, kind, step.Id, () =>
        {
            foreach (HistoryChange change in step.Changes.Reverse())
            {
                TakeBack(identity, change);
            }
        });
    }

    private void TakeBack(Identity identity, HistoryChange change)
    {
        switch (change.Kind)
        {
            case ChangeKind.Create when change.Detail == HistoryChange.EmptyDirectory && store.DirectoryExists(change.Path) && store.GetNames(change.Path).Count > 0:
                // Something came into it later, which is not part of this step.
                break;

            case ChangeKind.Create when store.Exists(change.Path):
                files.Delete(identity, change.Path);
                break;

            case ChangeKind.Write or ChangeKind.Delete:
                Write(identity, change.Path, history.Read(change.Hash), change.Ownership);
                break;

            case ChangeKind.Append when store.FileExists(change.Path):
                files.WriteAllBytes(identity, change.Path, Shorten(files.ReadAllBytes(identity, change.Path), change.Size, change.Detail));
                break;

            case ChangeKind.DeleteDirectory:
                EnsureDirectory(identity, change.Path);
                files.GiveBack(change.Path, change.Ownership);
                break;

            case ChangeKind.Move:
                SailPath target = SailPath.Parse(change.Detail);
                if (!store.Exists(target))
                {
                    throw new IOException($"{target} is not there any more.");
                }

                EnsureDirectory(identity, change.Path.Parent);
                files.Move(identity, target, change.Path);
                break;

            case ChangeKind.Setting when int.TryParse(change.Detail, out int value):
                RequireAdministrator(identity);
                settings.Set(change.Subject, value, identity.Name);
                break;
        }
    }

    /// <returns>Whether something has changed.</returns>
    private bool Write(Identity identity, SailPath path, byte[] contents, Ownership? ownership)
    {
        bool isNew = !store.FileExists(path);
        if (!isNew && store.GetFileSize(path) == contents.Length && store.ReadAllBytes(path).AsSpan().SequenceEqual(contents))
        {
            return false;
        }

        EnsureDirectory(identity, path.Parent);
        files.WriteAllBytes(identity, path, contents);
        if (isNew)
        {
            // Somebody else must not read it only because it was deleted for a while.
            files.GiveBack(path, ownership);
        }

        return true;
    }

    private void EnsureDirectory(Identity identity, SailPath path)
    {
        if (!store.DirectoryExists(path))
        {
            EnsureDirectory(identity, path.Parent);
            files.CreateDirectory(identity, path);
        }
    }
}
