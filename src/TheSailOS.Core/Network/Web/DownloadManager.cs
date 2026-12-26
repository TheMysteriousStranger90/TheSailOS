using System.Security.Cryptography;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network.Web;

/// <summary>
/// Loads files from the web in the background. What has arrived is kept in <c>/System/Downloads</c>, so that a download
/// goes on after a break or a restart; only a complete file appears in the directory of the user.
/// </summary>
public sealed class DownloadManager
{
    private const int MaximumRunning = 2;
    private const int MaximumAttempts = 5;
    private const int BufferSize = 32 * 1024;

    /// <summary>Written at once: the disk is slow with many small pieces.</summary>
    private const int PieceSize = 512 * 1024;

    /// <summary>Stays free, so that the system can go on working.</summary>
    private const long SpareSpace = 4 * 1024 * 1024;
    private const long SpeedInterval = 1000;

    private static readonly SailPath s_directory = SailPath.Parse("/System/Downloads");

    private readonly Lock _lock = new();
    private readonly DiskStore _store;
    private readonly FileService _files;
    private readonly IDiskControl _disks;
    private readonly ProcessTable _processes;
    private readonly SessionTable _sessions;
    private readonly DownloadList _list;
    private readonly Dictionary<string, List<Download>> _users = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SailProcess> _running = [];
    private readonly Queue<(ShellSession Session, string Id)> _waiting = new();

    /// <summary>Who holds a part of a file right now, even if the user has already given it up.</summary>
    private readonly HashSet<string> _busy = [];

    public DownloadManager(SailSystem system, IDiskControl disks, ProcessTable processes, SessionTable sessions)
    {
        ArgumentNullException.ThrowIfNull(system);

        _store = system.Store;
        _files = system.Files;
        _disks = disks;
        _processes = processes;
        _sessions = sessions;
        _list = new DownloadList(system.Files);
    }

    /// <summary>The newest first. Reads the disk the first time.</summary>
    public IReadOnlyList<Download> GetAll(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        List<Download> downloads = Load(session);
        lock (_lock)
        {
            return [.. downloads];
        }
    }

    public Download? Find(ShellSession session, string id) => GetAll(session).FirstOrDefault(download => download.Id == id);

    /// <summary>Begins a download.</summary>
    /// <param name="session">Who wants the file.</param>
    /// <param name="address">Where it is.</param>
    /// <param name="target">Its path, or a directory for it. An existing file is never replaced: the new one gets another name.</param>
    /// <param name="checksum">The SHA-256 it must have, or <see langword="null"/>.</param>
    public Download Add(ShellSession session, Uri address, SailPath target, string? checksum = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(target);

        SailPath file = _store.DirectoryExists(target) ? target.Combine(WebAddress.GetFileName(address)) : target;
        _files.RequireWritable(session.Identity, file);
        var download = new Download(Convert.ToHexString(RandomNumberGenerator.GetBytes(8)), address, file)
        {
            State = DownloadState.Waiting,
            Checksum = checksum?.ToUpperInvariant(),
            IsChecked = checksum is not null,
        };

        List<Download> downloads = Load(session);
        lock (_lock)
        {
            downloads.Insert(0, download);
            _waiting.Enqueue((session, download.Id));
        }

        Save(session);
        StartNext();
        return download;
    }

    public void Pause(ShellSession session, string id)
    {
        Change(session, id, static download => download.IsActive ? download with { State = DownloadState.Paused, BytesPerSecond = 0 } : download);
        Stop(id);
        Save(session);
    }

    /// <summary>Goes on where it has stopped, if the server allows it.</summary>
    public void Resume(ShellSession session, string id)
    {
        bool isChanged = false;
        Change(session, id, download =>
        {
            isChanged = download.State is DownloadState.Paused or DownloadState.Failed;
            return isChanged ? download with { State = DownloadState.Waiting, Error = null } : download;
        });
        if (isChanged)
        {
            lock (_lock)
            {
                _waiting.Enqueue((session, id));
            }

            Save(session);
            StartNext();
        }
    }

    /// <summary>Takes it from the list. A complete file stays where it is, a part of one is deleted.</summary>
    public void Remove(ShellSession session, string id)
    {
        ArgumentNullException.ThrowIfNull(session);
        List<Download> downloads = Load(session);
        bool isBusy;
        lock (_lock)
        {
            downloads.RemoveAll(download => download.Id == id);
            isBusy = _busy.Contains(id);
        }

        Stop(id);
        if (!isBusy)
        {
            DeletePart(session, id);
        }

        Save(session);
    }

    private static SailPath GetPart(ShellSession session, string id) => s_directory.Combine($"{session.UserName}-{id}");

    private List<Download> Load(ShellSession session)
    {
        lock (_lock)
        {
            if (_users.TryGetValue(session.UserName, out List<Download>? known))
            {
                return known;
            }
        }

        // Not while holding the lock: the disk may be busy, and the desktop asks twice a second.
        List<Download> loaded = [.. _list.Load(session).DistinctBy(static download => download.Id).Select(download =>
            download.State == DownloadState.Done ? download : download with { Received = GetPartLength(session, download.Id) })];
        lock (_lock)
        {
            return _users.TryAdd(session.UserName, loaded) ? loaded : _users[session.UserName];
        }
    }

    private long GetPartLength(ShellSession session, string id)
    {
        lock (_store.SyncRoot)
        {
            SailPath part = GetPart(session, id);
            return _store.FileExists(part) ? _store.GetFileSize(part) : 0;
        }
    }

    private void DeletePart(ShellSession session, string id)
    {
        lock (_store.SyncRoot)
        {
            SailPath part = GetPart(session, id);
            if (_store.FileExists(part))
            {
                _store.DeleteFile(part);
            }
        }
    }

    private void Save(ShellSession session)
    {
        try
        {
            _list.Change(session, _ => GetAll(session));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The disk is full. The download itself does not depend on the list.
        }
    }

    private Download? Change(ShellSession session, string id, Func<Download, Download> change)
    {
        List<Download> downloads = Load(session);
        lock (_lock)
        {
            int index = downloads.FindIndex(download => download.Id == id);
            return index < 0 ? null : downloads[index] = change(downloads[index]);
        }
    }

    private void Stop(string id)
    {
        lock (_lock)
        {
            _running.GetValueOrDefault(id)?.Cancel();
        }
    }

    private void StartNext()
    {
        while (true)
        {
            ShellSession session;
            string id;
            lock (_lock)
            {
                if (_busy.Count >= MaximumRunning || !_waiting.TryDequeue(out var next))
                {
                    return;
                }

                (session, id) = next;

                // Paused and continued quickly: the old run still has the file. It starts the next one when it ends.
                if (_busy.Contains(id))
                {
                    _waiting.Enqueue(next);
                    return;
                }

                if (_users[session.UserName].Find(download => download.Id == id) is not { State: DownloadState.Waiting })
                {
                    continue;
                }

                _busy.Add(id);
            }

            Change(session, id, static download => download with { State = DownloadState.Running });
            try
            {
                SailProcess process = _processes.Start("download", session.UserName, ProcessKind.Job, process => Run(process, session, id));
                lock (_lock)
                {
                    if (_busy.Contains(id))
                    {
                        _running[id] = process;
                    }
                }
            }
            catch (InvalidOperationException exception)
            {
                // There is no memory for another process.
                lock (_lock)
                {
                    _busy.Remove(id);
                }

                Fail(session, id, exception.Message);
            }
        }
    }

    private void Run(SailProcess process, ShellSession session, string id)
    {
        try
        {
            Load(process, session, id);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            Fail(session, id, exception.Message);
        }
        finally
        {
            bool isRemoved = Find(session, id) is null;
            if (isRemoved)
            {
                DeletePart(session, id);
            }

            lock (_lock)
            {
                _busy.Remove(id);
                _running.Remove(id);
            }

            StartNext();
        }
    }

    private void Fail(ShellSession session, string id, string error)
    {
        if (Change(session, id, download => download.IsActive ? download with { State = DownloadState.Failed, Error = error, BytesPerSecond = 0 } : download)
            is { State: DownloadState.Failed } failed)
        {
            Save(session);
            _sessions.Notify(session.UserName, $"{failed.Target.Name}: {error}");
        }
    }

    private void Load(SailProcess process, ShellSession session, string id)
    {
        for (int attempt = 1; !IsStopped(process, session, id); attempt++)
        {
            long before = GetPartLength(session, id);
            try
            {
                if (Receive(process, session, id))
                {
                    Finish(process, session, id);
                }

                return;
            }
            catch (WebFailedException failure) when (failure.Failure is WebFailure.Broken or WebFailure.TimedOut or WebFailure.NoConnection)
            {
                // As long as something arrives between two breaks, it is worth going on.
                attempt = GetPartLength(session, id) > before ? 1 : attempt;
                if (attempt >= MaximumAttempts)
                {
                    throw;
                }

                Change(session, id, static download => download with { BytesPerSecond = 0 });
                process.Sleep(TimeSpan.FromSeconds(attempt));
            }
        }
    }

    private bool IsStopped(SailProcess process, ShellSession session, string id)
    {
        if (process.IsCancelled && Find(session, id) is { State: DownloadState.Running })
        {
            // Somebody has ended the process, not the download.
            Change(session, id, static download => download with { State = DownloadState.Paused, BytesPerSecond = 0 });
            Save(session);
        }

        return Find(session, id) is not { State: DownloadState.Running };
    }

    /// <returns>Whether everything is here.</returns>
    private bool Receive(SailProcess process, ShellSession session, string id)
    {
        SailPath part = GetPart(session, id);
        Download download = Find(session, id)!;
        long length = GetPartLength(session, id);

        // Without a version nobody can tell whether the file is still the same one.
        if (length > 0 && (download.Version is null || length > int.MaxValue))
        {
            DeletePart(session, id);
            length = 0;
        }

        // The last piece came right before the break.
        if (length > 0 && length == download.Total)
        {
            return true;
        }

        using WebAnswer answer = WebLoader.Open(new WebQuery(download.Address) { Start = (int)length, Version = download.Version });
        if (length > 0 && !answer.StartsAt((int)length))
        {
            DeletePart(session, id);
            length = 0;
        }

        long? total = length + answer.Length;
        RequireSpace(total - length ?? 0);
        Change(session, id, current => current with { Received = length, Total = total, Version = answer.Version });
        Save(session);
        _store.CreateDirectory(s_directory);

        byte[] buffer = new byte[BufferSize];
        byte[] piece = new byte[PieceSize];
        int filled = 0;
        long measured = Environment.TickCount64;
        long receivedThen = length;
        long received = length;
        try
        {
            while (answer.Read(buffer) is var count and > 0)
            {
                if (filled + count > piece.Length)
                {
                    WritePiece(part, piece, ref filled);
                }

                buffer.AsSpan(0, count).CopyTo(piece.AsSpan(filled));
                filled += count;
                received += count;
                long now = Environment.TickCount64;
                if (now - measured >= SpeedInterval)
                {
                    int speed = (int)((received - receivedThen) * 1000 / (now - measured));
                    (measured, receivedThen) = (now, received);
                    Change(session, id, current => current with { Received = received, BytesPerSecond = current.State == DownloadState.Running ? speed : 0 });
                }

                if (IsStopped(process, session, id))
                {
                    return false;
                }
            }
        }
        finally
        {
            // Also after a break: what is here does not have to come again.
            WritePiece(part, piece, ref filled);
            Change(session, id, current => current with { Received = received });
        }

        if (total is { } expected && received != expected)
        {
            throw new WebFailedException(WebFailure.Broken, $"{answer.Address.Host} sent {received} of {expected} bytes");
        }

        return true;
    }

    private void WritePiece(SailPath part, byte[] piece, ref int filled)
    {
        if (filled > 0)
        {
            RequireSpace(filled);
            _store.Append(part, piece.AsSpan(0, filled));
            filled = 0;
        }
    }

    private void RequireSpace(long length)
    {
        ulong free;
        lock (_store.SyncRoot)
        {
            free = _disks.GetSpace().Free;
        }

        if (free < (ulong)(length + SpareSpace))
        {
            throw new IOException("There is not enough room on the disk.");
        }
    }

    private void Finish(SailProcess process, ShellSession session, string id)
    {
        SailPath part = GetPart(session, id);
        lock (_store.SyncRoot)
        {
            // An empty file has no pieces.
            if (!_store.FileExists(part))
            {
                _store.CreateDirectory(s_directory);
                _store.WriteDirectly(part, []);
            }
        }

        string? checksum = _store.ComputeSha256(part, () => process.IsCancelled);
        if (checksum is null || IsStopped(process, session, id))
        {
            IsStopped(process, session, id);
            return;
        }

        Download download = Find(session, id)!;
        if (download.IsChecked && checksum != download.Checksum)
        {
            DeletePart(session, id);
            throw new InvalidDataException("The checksum is wrong. This is not the file that was meant.");
        }

        SailPath target;
        lock (_store.SyncRoot)
        {
            target = _files.FindFreeName(session.Identity, download.Target);
            _files.Adopt(session.Identity, part, target);
        }

        Change(session, id, current => current with
        {
            State = DownloadState.Done,
            Target = target,
            Total = current.Received,
            Checksum = checksum,
            BytesPerSecond = 0,
        });
        Save(session);
        _sessions.Notify(session.UserName, $"{target.Name}: 100 %");
    }
}
