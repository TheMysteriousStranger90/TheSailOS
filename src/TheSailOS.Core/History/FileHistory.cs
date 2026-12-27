using System.Text;
using TheSailOS.Core.Security;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.History;

/// <summary>
/// Remembers what files and settings were before each change, in <c>/System/History</c>. The old contents are files named
/// by their checksum, so the same contents are there only once; <c>changes.log</c> says what happened when.
/// </summary>
/// <remarks>
/// The order makes a power failure harmless: first the old contents, then the line in the log, then the change itself.
/// Contents without a line are deleted later, a line without its change does no harm. The history never keeps anybody
/// from working: if there is no room, old steps go, and if that does not help, the change is made without it.
/// All members take <see cref="DiskStore.SyncRoot"/>.
/// </remarks>
public sealed class FileHistory
{
    /// <summary>The file in a home directory that lists what has no history, a name or a pattern in each line.</summary>
    public const string IgnoreFileName = IgnoreRules.FileName;

    private const long Mebibyte = 1024 * 1024;

    /// <summary>So many changes of one file in a minute are enough; a program that writes all the time gets one step.</summary>
    private const int MaximumBurst = 5;

    /// <summary>They stay however old they seem: the clock may have been set wrong.</summary>
    private const int AlwaysKept = 50;

    /// <summary>So many lines that mean nothing any more are worth writing the log anew.</summary>
    private const int MaximumDeadLines = 500;
    private static readonly TimeSpan s_burst = TimeSpan.FromMinutes(1);

    private static readonly SailPath s_system = SailPath.Parse("/System");
    private static readonly SailPath s_directory = s_system.Combine("History");
    private static readonly SailPath s_log = s_directory.Combine("changes.log");

    private readonly DiskStore _store;
    private readonly SystemSettings _settings;
    private readonly TimeProvider _clock;
    private readonly IgnoreRules _rules;
    private readonly List<HistoryStep> _steps = [];

    /// <summary>How many changes need each of the kept contents.</summary>
    private readonly Dictionary<string, (long Size, int Uses)> _contents = new(StringComparer.Ordinal);
    private int _lastId;
    private int _deadLines;
    private long _bytes;
    private int _lost;

    /// <summary>The step that is being made, and why.</summary>
    private OpenStep? _open;
    private int _revision;

    /// <summary>The setting may ask for more than a small disk has.</summary>
    private long _capacityLimit = long.MaxValue;

    /// <summary>Lines that are not in the log yet. They go there before the change they are about.</summary>
    private readonly StringBuilder _pending = new();

    public FileHistory(DiskStore store, SystemSettings settings, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _store = store;
        _settings = settings;
        _clock = clock;
        _rules = new IgnoreRules(store);
        Load();
    }

    /// <summary>All steps, the oldest first.</summary>
    public IReadOnlyList<HistoryStep> Steps
    {
        get
        {
            lock (_store.SyncRoot)
            {
                return [.. _steps];
            }
        }
    }

    public HistoryUsage Usage
    {
        get
        {
            lock (_store.SyncRoot)
            {
                return new HistoryUsage(_steps.Count, _bytes, _steps.Count > 0 ? _steps[0].Time : null, _lost);
            }
        }
    }

    /// <summary>The room for old contents, in bytes.</summary>
    public long MaximumBytes => Math.Min(_settings["history.max-mebibytes"] * Mebibyte, _capacityLimit);

    /// <summary>Going back in time is always written down, otherwise it could not be taken back.</summary>
    private bool IsEnabled => _settings["history.enabled"] == 1 || IsGoingBack;

    /// <summary>Rises with every change, so that a view knows when to look again without waiting for the disk.</summary>
    public int Revision => Volatile.Read(ref _revision);

    private bool IsGoingBack => _open is { Kind: not StepKind.Normal };

    /// <summary>The history never takes more than a quarter of the disk.</summary>
    public void SetCapacity(long diskSize) => Volatile.Write(ref _capacityLimit, diskSize / 4);

    /// <summary>Everything that changes until the result is disposed becomes one step. Hold <see cref="DiskStore.SyncRoot"/> meanwhile.</summary>
    internal IDisposable Begin(string user, StepKind kind = StepKind.Normal, int reference = 0)
    {
        // Inside of another one it is a part of the larger step.
        bool isOuter = _open is null;
        _open ??= new OpenStep(user, kind, reference);
        return new StepEnd(isOuter ? this : null);
    }

    /// <param name="identity">Who does it.</param>
    /// <param name="path">What is going to be there.</param>
    /// <param name="isEmptyDirectory">Whether it is a new directory. Taking that back must not delete what came into it later.</param>
    internal void NoteCreate(Identity identity, SailPath path, bool isEmptyDirectory = false)
    {
        if (IsWanted(path))
        {
            Add(identity.Name, new HistoryChange(ChangeKind.Create, path.Value) { Detail = isEmptyDirectory ? HistoryChange.EmptyDirectory : "" });
            Commit();
        }

        _rules.Forget(path);
    }

    /// <summary>A file is about to get new contents.</summary>
    internal void NoteWrite(Identity identity, SailPath path, ReadOnlySpan<byte> contents, Ownership ownership)
    {
        if (IsWanted(path) && !IsBurst(identity.Name, path, isAppend: false))
        {
            byte[]? old = ReadForKeeping(path);
            if (old is null || !contents.SequenceEqual(old))
            {
                Add(identity.Name, Keep(ChangeKind.Write, path, old, ownership));
                Commit();
            }
        }

        _rules.Forget(path);
    }

    /// <summary>Something is about to be added to a file. A checksum is enough: the old contents stay at the beginning.</summary>
    internal void NoteAppend(Identity identity, SailPath path, Ownership ownership)
    {
        if (IsWanted(path) && !IsBurst(identity.Name, path, isAppend: true))
        {
            Add(identity.Name, new HistoryChange(ChangeKind.Append, path.Value)
            {
                Size = _store.GetFileSize(path),
                Detail = ReadForKeeping(path) is { } contents ? HashOf(contents) : "",
                Ownership = ownership,
            });
            Commit();
        }

        _rules.Forget(path);
    }

    /// <summary>A file, or a directory with everything in it, is about to be deleted.</summary>
    internal void NoteDelete(Identity identity, SailPath path, PermissionCatalog catalog)
    {
        if (IsEnabled)
        {
            using (Begin(identity.Name))
            {
                NoteTree(identity.Name, path, catalog);
                Commit();
            }
        }

        _rules.Forget(path);
    }

    /// <summary>Something is about to get another name. It is noted also for the trash, where its contents have no history.</summary>
    internal void NoteMove(Identity identity, SailPath from, SailPath to)
    {
        if (IsEnabled && !to.IsWithin(s_system) && (!_rules.IsIgnored(from) || !_rules.IsIgnored(to)))
        {
            Add(identity.Name, new HistoryChange(ChangeKind.Move, from.Value) { Detail = to.Value });
            Commit();
        }

        _rules.Forget(from);
        _rules.Forget(to);
    }

    internal void NoteSetting(string user, string name, string oldValue)
    {
        lock (_store.SyncRoot)
        {
            if (IsEnabled)
            {
                Add(user, new HistoryChange(ChangeKind.Setting, name) { Detail = oldValue });
                Commit();
            }
        }
    }

    /// <summary>A step that takes something back has to be there even if nothing was left to change, otherwise it would be tried again.</summary>
    internal void CompleteStep()
    {
        if (_open is { Step: null, Kind: StepKind.Undo or StepKind.Redo } open)
        {
            Add(open.User, new HistoryChange(ChangeKind.Snapshot, ""));
            Commit();
        }
    }

    internal HistoryStep NoteSnapshot(string user, string name)
    {
        lock (_store.SyncRoot)
        {
            Add(user, new HistoryChange(ChangeKind.Snapshot, OneLine(name)));
            Commit();
            return _steps[^1];
        }
    }

    /// <summary>The old contents of a change.</summary>
    /// <exception cref="IOException">They were not kept, or the disk has damaged them.</exception>
    internal byte[] Read(string hash)
    {
        lock (_store.SyncRoot)
        {
            if (!_contents.ContainsKey(hash))
            {
                throw new IOException("This version was not kept.");
            }

            byte[] contents = _store.ReadAllBytes(PathOf(hash));
            return HashOf(contents) == hash ? contents : throw new IOException("This version is damaged.");
        }
    }

    /// <summary>Gives room back when the disk is full.</summary>
    /// <returns>Whether something was deleted, so that it is worth trying again.</returns>
    internal bool MakeRoom()
    {
        lock (_store.SyncRoot)
        {
            // Half of it, but never the step that is just being made.
            long wanted = _bytes / 2;
            long before = _bytes;
            while (_bytes > wanted && DropOldest())
            {
            }

            return _bytes < before;
        }
    }

    /// <summary>Drops what is older than the setting allows. Called from time to time.</summary>
    public void DropExpired()
    {
        lock (_store.SyncRoot)
        {
            DateTimeOffset limit = _clock.GetUtcNow() - TimeSpan.FromDays(_settings["history.max-days"]);
            while (_steps.Count > AlwaysKept && _steps[0].Time < limit && DropOldest())
            {
            }
        }
    }

    /// <summary>Deletes contents that no line needs: what a power failure has left. Looks at the whole directory, so it runs in the background.</summary>
    public void DeleteLeftovers()
    {
        lock (_store.SyncRoot)
        {
            if (!_store.DirectoryExists(s_directory))
            {
                return;
            }

            foreach (string group in _store.GetNames(s_directory).Where(name => name.Length == 2))
            {
                SailPath directory = s_directory.Combine(group);
                foreach (string name in _store.GetNames(directory).Where(name => !_contents.ContainsKey(name)))
                {
                    _store.DeleteFile(directory.Combine(name));
                }
            }
        }
    }

    /// <summary>Deletes everything the history knows about a path and what is below it, also under the names it had before.</summary>
    public void Forget(SailPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        lock (_store.SyncRoot)
        {
            var names = new List<SailPath> { path };
            var forgotten = new HashSet<HistoryChange>(ReferenceEqualityComparer.Instance);
            foreach (HistoryChange change in _steps.SelectMany(step => step.Changes).Where(change => change.IsAboutFiles).Reverse())
            {
                SailPath? target = change.Kind == ChangeKind.Move ? SailPath.Parse(change.Detail) : null;
                if (target is not null && names.Find(target.IsWithin) is not null)
                {
                    // It came from another place into this one.
                    names.Add(change.Path);
                    forgotten.Add(change);
                }
                else if (target is not null && names.Find(name => name.IsWithin(target)) is { } inside)
                {
                    // A directory around it was moved. Others may need that change.
                    names.Add(SailPath.Parse(change.Subject + inside.Value[target.Value.Length..]));
                }
                else if (names.Exists(change.Path.IsWithin))
                {
                    forgotten.Add(change);
                }
            }

            // What went through the trash has left its contents there. The numbers in the trash are never used twice.
            SailPath[] trashed =
            [
                .. forgotten.Where(change => change.Kind == ChangeKind.Move).Select(change => SailPath.Parse(change.Detail))
                    .Where(target => IgnoreRules.IsTrash(target.Parent)),
            ];
            Rewrite(change => forgotten.Contains(change) || (change.IsAboutFiles && Array.Exists(trashed, change.Path.IsWithin)) ? null : change);
        }
    }

    /// <summary>The home directory of a renamed user has another path now.</summary>
    internal void RenameUser(string oldName, string newName, SailPath oldHome, SailPath newHome)
    {
        Rewrite(
            change => change with
            {
                Subject = change.IsAboutFiles ? Rebase(change.Subject) : change.Subject,
                Detail = change.Kind == ChangeKind.Move ? Rebase(change.Detail) : change.Detail,
                Ownership = ReplaceOwner(change.Ownership, oldName, newName),
            },
            user => user.Equals(oldName, StringComparison.OrdinalIgnoreCase) ? newName : user);

        string Rebase(string path) => SailPath.Parse(path).IsWithin(oldHome) ? newHome.Value + path[oldHome.Value.Length..] : path;
    }

    /// <summary>A deleted user leaves no versions; those of files elsewhere go to the heir.</summary>
    internal void DeleteUser(string name, string heir, SailPath home)
    {
        Forget(home);
        Rewrite(
            change => change with { Ownership = ReplaceOwner(change.Ownership, name, heir) },
            user => user.Equals(name, StringComparison.OrdinalIgnoreCase) ? heir : user);
    }

    private static Ownership? ReplaceOwner(Ownership? ownership, string oldName, string newName) =>
        ownership is not null && ownership.Owner.Equals(oldName, StringComparison.OrdinalIgnoreCase) ? ownership with { Owner = newName } : ownership;

    private static SailPath PathOf(string hash) => s_directory.Combine(hash[..2]).Combine(hash);

    /// <summary>The name of contents.</summary>
    internal static string HashOf(ReadOnlySpan<byte> contents) => Convert.ToHexString(Sha256.Compute(contents));

    private static string OneLine(string text) => string.Concat(text.Where(character => !char.IsControl(character)));

    private bool IsWanted(SailPath path) => IsGoingBack ? !path.IsWithin(s_system) && !path.IsWithin(VolumeTable.Directory) : IsEnabled && !_rules.IsIgnored(path);

    /// <summary>In the trash files have numbers for names. Those that had no history before get none there.</summary>
    private bool WasIgnored(SailPath path)
    {
        if (!IgnoreRules.IsTrash(path.Parent))
        {
            return false;
        }

        HistoryChange? move = _steps.SelectMany(step => step.Changes).LastOrDefault(change => change.Kind == ChangeKind.Move && change.Detail == path.Value);
        return move is not null && _rules.IsIgnored(move.Path);
    }

    /// <summary>Whether a file is written again and again. The version before the first of these changes is enough.</summary>
    private bool IsBurst(string user, SailPath path, bool isAppend)
    {
        // What takes something back has to be complete. And a file that was only added to must not be replaced unnoticed:
        // its old contents are nowhere else.
        if (IsGoingBack || (!isAppend && _steps is [.., { Changes: [.., { Kind: ChangeKind.Append }] }]))
        {
            return false;
        }

        DateTimeOffset start = _clock.GetUtcNow() - s_burst;
        int count = 0;
        for (int i = _steps.Count - 1; i >= 0 && count < MaximumBurst; i--)
        {
            if (_steps[i] is not { Kind: StepKind.Normal, Changes: [{ Kind: ChangeKind.Write or ChangeKind.Append or ChangeKind.Create } change] } step
                || step.Time < start || step.User != user || change.Subject != path.Value)
            {
                return false;
            }

            count++;
        }

        return count == MaximumBurst;
    }

    /// <returns>The contents, or <see langword="null"/> if the file is too large to be kept.</returns>
    private byte[]? ReadForKeeping(SailPath path)
    {
        long size = _store.GetFileSize(path);
        return size > _settings["history.max-file-mebibytes"] * Mebibyte || size > MaximumBytes ? null : _store.ReadAllBytes(path);
    }

    private void NoteTree(string user, SailPath path, PermissionCatalog catalog)
    {
        if (!IsWanted(path) || WasIgnored(path))
        {
            return;
        }

        bool isDirectory = _store.DirectoryExists(path);
        Ownership ownership = catalog.Get(path, isDirectory);
        if (!isDirectory)
        {
            Add(user, Keep(ChangeKind.Delete, path, ReadForKeeping(path), ownership));
            return;
        }

        Add(user, new HistoryChange(ChangeKind.DeleteDirectory, path.Value) { Ownership = ownership });
        foreach (string name in _store.GetNames(path))
        {
            NoteTree(user, path.Combine(name), catalog);
        }
    }

    /// <summary>Saves the contents a file has now.</summary>
    /// <param name="kind">What is going to happen to it.</param>
    /// <param name="path">The file.</param>
    /// <param name="contents">What is in it, or <see langword="null"/> if that is not kept.</param>
    /// <param name="ownership">Who may read it.</param>
    private HistoryChange Keep(ChangeKind kind, SailPath path, byte[]? contents, Ownership ownership)
    {
        var change = new HistoryChange(kind, path.Value) { Size = contents?.Length ?? _store.GetFileSize(path), Ownership = ownership };
        if (contents is null)
        {
            return IsGoingBack ? throw new IOException($"{path} is too large to be kept, so this could not be taken back.") : change;
        }

        string hash = HashOf(contents);
        bool isKept = _contents.ContainsKey(hash) || TryWrite(() =>
        {
            SailPath file = PathOf(hash);
            _store.CreateDirectory(file.Parent);
            _store.WriteDirectly(file, contents);
        });
        return isKept ? change with { Hash = hash }
            : IsGoingBack ? throw new IOException($"There is no room to keep {path} as it is now, so this could not be taken back.")
            : change;
    }

    private void Add(string user, HistoryChange change)
    {
        // Whoever makes only one change has not begun a step.
        using (Begin(user))
        {
            OpenStep open = _open!;
            if (open.Step is null)
            {
                open.Step = new HistoryStep(++_lastId, _clock.GetUtcNow(), open.User, open.Kind, open.Reference, open.Changes);
                Remember(open.Step);
            }

            open.Changes.Add(change);
            Interlocked.Increment(ref _revision);
            _pending.Append(HistoryLine.Format(open.Step, change));
            Use(change);
        }
    }

    /// <summary>Writes the new lines. After that the change itself may happen.</summary>
    private void Commit()
    {
        while (_bytes > MaximumBytes && DropOldest())
        {
        }

        if (_pending.Length > 0)
        {
            byte[] lines = Encoding.UTF8.GetBytes(_pending.ToString());
            _pending.Clear();
            TryWrite(() =>
            {
                _store.CreateDirectory(s_directory);
                _store.Append(s_log, lines);
            });
        }
    }

    /// <summary>Adds a step to the list and marks the one it takes back.</summary>
    private void Remember(HistoryStep step)
    {
        _steps.Add(step);
        HistoryStep? target = step.Reference == 0 ? null : _steps.Find(candidate => candidate.Id == step.Reference);
        if (target is null || step.Kind is not (StepKind.Undo or StepKind.Redo))
        {
            return;
        }

        target.IsUndone = true;
        if (step.Kind == StepKind.Redo && _steps.Find(candidate => candidate.Id == target.Reference) is { } original)
        {
            // Taking back the undo brings the first step into force again.
            original.IsUndone = false;
        }
    }

    private void Use(HistoryChange change)
    {
        if (change.Hash.Length > 0)
        {
            (long size, int uses) = _contents.GetValueOrDefault(change.Hash, (change.Size, 0));
            _bytes += uses == 0 ? size : 0;
            _contents[change.Hash] = (size, uses + 1);
        }
    }

    /// <summary>Gives the contents of a change back and deletes them if nobody needs them.</summary>
    private void Release(HistoryChange change)
    {
        if (change.Hash.Length == 0 || !_contents.TryGetValue(change.Hash, out (long Size, int Uses) kept))
        {
            return;
        }

        if (kept.Uses > 1)
        {
            _contents[change.Hash] = kept with { Uses = kept.Uses - 1 };
            return;
        }

        _contents.Remove(change.Hash);
        _bytes -= kept.Size;
        try
        {
            _store.DeleteFile(PathOf(change.Hash));
        }
        catch (IOException)
        {
            // DeleteLeftovers finds it.
        }
    }

    /// <returns>False if there is no step left to drop.</returns>
    private bool DropOldest()
    {
        // Whoever goes back in time still needs what is there.
        if (_steps.Count == 0 || IsGoingBack || _steps[0].Id == _open?.Step?.Id)
        {
            return false;
        }

        HistoryStep oldest = _steps[0];
        _steps.RemoveAt(0);
        _deadLines += oldest.Changes.Count + 1;

        // The note comes before the files go: otherwise a power failure would leave lines without their contents.
        if (_deadLines > MaximumDeadLines)
        {
            Save();
        }
        else
        {
            TryWrite(() => _store.Append(s_log, Encoding.UTF8.GetBytes(HistoryLine.FormatPrune(oldest.Id + 1))), mayDrop: false);
        }

        foreach (HistoryChange change in oldest.Changes)
        {
            Release(change);
        }

        return true;
    }

    /// <summary>Writes to the disk. If there is no room, old steps make some, once.</summary>
    /// <returns>Whether it has worked.</returns>
    private bool TryWrite(Action write, bool mayDrop = true)
    {
        try
        {
            write();
            return true;
        }
        catch (IOException) when (mayDrop && MakeRoom())
        {
            return TryWrite(write, mayDrop: false);
        }
        catch (IOException)
        {
            _lost++;
            return false;
        }
    }

    /// <summary>Changes the whole history, for example because something has to disappear from it.</summary>
    /// <param name="convert">Gives the new change, or <see langword="null"/> to remove it.</param>
    /// <param name="convertUser">Gives the new name of a user.</param>
    private void Rewrite(Func<HistoryChange, HistoryChange?> convert, Func<string, string>? convertUser = null)
    {
        lock (_store.SyncRoot)
        {
            var released = new List<HistoryChange>();
            for (int i = _steps.Count - 1; i >= 0; i--)
            {
                HistoryStep step = _steps[i];
                var changes = new List<HistoryChange>();
                foreach (HistoryChange change in step.Changes)
                {
                    if (convert(change) is { } converted)
                    {
                        changes.Add(converted);
                    }
                    else
                    {
                        released.Add(change);
                    }
                }

                if (changes.Count == 0)
                {
                    _steps.RemoveAt(i);
                }
                else
                {
                    _steps[i] = step with { Changes = changes, User = convertUser?.Invoke(step.User) ?? step.User };
                }
            }

            Interlocked.Increment(ref _revision);
            Save();
            released.ForEach(Release);
        }
    }

    /// <summary>Writes the log anew without the lines that mean nothing any more.</summary>
    private void Save()
    {
        var text = new StringBuilder();
        foreach (HistoryStep step in _steps)
        {
            foreach (HistoryChange change in step.Changes)
            {
                text.Append(HistoryLine.Format(step, change));
            }
        }

        byte[] bytes = Encoding.UTF8.GetBytes(text.ToString());
        if (TryWrite(() =>
            {
                _store.CreateDirectory(s_directory);
                _store.WriteAllBytes(s_log, bytes);
            }, mayDrop: false))
        {
            _deadLines = 0;
            _pending.Clear();
        }
    }

    private void Load()
    {
        if (!_store.FileExists(s_log))
        {
            return;
        }

        bool isDamaged = false;
        List<HistoryChange> changes = [];
        string text = Encoding.UTF8.GetString(_store.ReadAllBytes(s_log));
        foreach (string line in text.Split('\n'))
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (!HistoryLine.TryParse(line, out HistoryStep? step, out int firstId))
            {
                isDamaged = true;
                continue;
            }

            if (step is null)
            {
                _deadLines += 1 + _steps.TakeWhile(old => old.Id < firstId).Sum(old => old.Changes.Count);
                _steps.RemoveAll(old => old.Id < firstId);
            }
            else if (_steps.Count > 0 && _steps[^1].Id == step.Id)
            {
                changes.AddRange(step.Changes);
            }
            else
            {
                changes = [.. step.Changes];
                Remember(step with { Changes = changes });
            }

            _lastId = Math.Max(_lastId, step?.Id ?? firstId - 1);
        }

        foreach (HistoryChange change in _steps.SelectMany(step => step.Changes))
        {
            Use(change);
        }

        // Half a line at the end would spoil the next one.
        if (DropMoveThatNeverHappened() || isDamaged || !text.EndsWith('\n'))
        {
            Save();
        }
    }

    /// <summary>
    /// The line comes before the move. After a power failure in between, the file is still at its old place, and going back
    /// in time would look for it at the new one.
    /// </summary>
    private bool DropMoveThatNeverHappened()
    {
        if (_steps is not [.., { Changes: [.., { Kind: ChangeKind.Move } move] } last]
            || _store.Exists(SailPath.Parse(move.Detail)) || !_store.Exists(move.Path))
        {
            return false;
        }

        if (last.Changes.Count == 1)
        {
            _steps.RemoveAt(_steps.Count - 1);
        }
        else
        {
            _steps[^1] = last with { Changes = [.. last.Changes.SkipLast(1)] };
        }

        return true;
    }

    /// <param name="user">Who does it.</param>
    /// <param name="kind">Why.</param>
    /// <param name="reference">The step it takes back, or 0.</param>
    private sealed class OpenStep(string user, StepKind kind, int reference)
    {
        public string User => user;

        public StepKind Kind => kind;

        public int Reference => reference;

        /// <summary>What it has become so far, or <see langword="null"/> while nothing has changed.</summary>
        public HistoryStep? Step { get; set; }

        /// <summary>The changes of the step.</summary>
        public List<HistoryChange> Changes { get; } = [];
    }

    /// <param name="history">The history whose step ends, or <see langword="null"/> if it is only a part of one.</param>
    private sealed class StepEnd(FileHistory? history) : IDisposable
    {
        public void Dispose()
        {
            if (history is not null)
            {
                history._open = null;
            }
        }
    }
}
