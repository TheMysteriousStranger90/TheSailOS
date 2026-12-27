using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using TheSailOS.Core.Security;

namespace TheSailOS.Core.Storage;

/// <summary>
/// Copies files of any size piece by piece, so that everybody else can use the disk meanwhile. The copy is made aside and
/// gets its name when it is complete: whatever happens before, there is no half of it.
/// </summary>
public sealed class FileTransfers
{
    /// <summary>What is smaller is copied at once.</summary>
    private const long SmallSize = 1024 * 1024;
    private const int FewItems = 50;

    /// <summary>On a stick there is no place aside. The names begin with a dot, so they are hidden.</summary>
    private const string PartPrefix = ".copy-";
    private static readonly SailPath s_directory = SailPath.Parse("/System/Transfers");

    private readonly DiskStore _store;
    private readonly FileService _files;
    private ImmutableArray<FileTransfer> _running = [];

    internal FileTransfers(DiskStore store, FileService files)
    {
        _store = store;
        _files = files;
        if (store.DirectoryExists(s_directory))
        {
            // What was cut off by the last end of the system.
            store.DeleteDirectory(s_directory);
        }
    }

    /// <summary>The large copies that are being made. It may be read at any time.</summary>
    public IReadOnlyList<FileTransfer> Running => _running;

    /// <summary>Asks how much room the system disk has, in bytes. Without it a full disk is noticed later.</summary>
    internal Func<ulong, ulong>? GetFreeSpace { get; set; }

    /// <summary>Whether something is being copied from or to a directory.</summary>
    public bool Uses(SailPath directory) => _running.Any(transfer => transfer.Source.IsWithin(directory) || transfer.Target.IsWithin(directory));

    /// <summary>Copies a file or a directory. The copy belongs to the caller.</summary>
    /// <param name="identity">The caller.</param>
    /// <param name="source">A file or a directory.</param>
    /// <param name="destination">The new name, or an existing directory to copy into.</param>
    /// <param name="onProgress">Called after each piece. It may throw to end the copy.</param>
    /// <returns>Where the copy is.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled.</exception>
    public SailPath Copy(Identity identity, SailPath source, SailPath destination, Action<FileTransfer>? onProgress = null)
    {
        CopyPlan plan;
        lock (_store.SyncRoot)
        {
            plan = _files.PlanCopy(identity, source, destination, isMove: false);
            if (IsSmall(plan))
            {
                return _files.Copy(identity, source, destination);
            }
        }

        return Run(identity, plan, isMove: false, onProgress);
    }

    /// <summary>Moves or renames. Only from one disk to another it has to be copied.</summary>
    /// <param name="identity">The caller.</param>
    /// <param name="source">A file or a directory.</param>
    /// <param name="destination">The new name, or an existing directory to move into.</param>
    /// <param name="onProgress">Called after each piece. It may throw to end the move; then everything stays where it was.</param>
    /// <returns>Where it is now.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled.</exception>
    public SailPath Move(Identity identity, SailPath source, SailPath destination, Action<FileTransfer>? onProgress = null)
    {
        CopyPlan plan;
        lock (_store.SyncRoot)
        {
            if (_store.AreOnOneVolume(source, destination))
            {
                return _files.Move(identity, source, destination);
            }

            plan = _files.PlanCopy(identity, source, destination, isMove: true);
            if (IsSmall(plan))
            {
                return _files.Move(identity, source, destination);
            }
        }

        return Run(identity, plan, isMove: true, onProgress);
    }

    /// <summary>Unpacks an archive into a new directory, or a single packed file beside it.</summary>
    /// <param name="identity">The caller.</param>
    /// <param name="archive">A ZIP, TAR or GZ file.</param>
    /// <param name="directory">Where the new directory goes. If its name is taken, it gets another one.</param>
    /// <param name="onProgress">Called after each piece. It may throw to end it; then nothing is left.</param>
    /// <returns>Where everything is, and how many links were left out.</returns>
    /// <exception cref="InvalidDataException">The archive is damaged or wants to write somewhere else.</exception>
    /// <exception cref="OperationCanceledException">It was cancelled.</exception>
    public (SailPath Target, int Skipped) Unpack(Identity identity, SailPath archive, SailPath directory, Action<FileTransfer>? onProgress = null)
    {
        ArgumentNullException.ThrowIfNull(archive);

        FileReader reader = _files.OpenReader(identity, archive);
        SailPath target = _files.FindFreeName(identity, _files.Enter(identity, directory).Combine(ArchiveReader.GetTitle(reader.Path.Name)));
        _files.RequireWritable(identity, target);

        // Nobody knows before how large the contents are, so the place in the archive tells how far it is.
        var transfer = new FileTransfer(identity.Name, reader.Path, target, reader.Length);
        int skipped = 0;
        MakeAside(transfer, (_, part) =>
        {
            var watched = new FileReader(_store, reader.Path, reader.Length) { OnRead = transfer.Add };
            bool hasDirectory = false;
            skipped = ArchiveReader.Read(watched, (entry, contents) =>
            {
                bool isAlone = !entry.IsDirectory && entry.Size < 0;
                if (!isAlone && !hasDirectory)
                {
                    _store.CreateDirectory(part);
                    hasDirectory = true;
                }

                UnpackEntry(entry, contents, isAlone ? part : null, part, transfer, onProgress);
            }, () => Watch(transfer, onProgress));
            if (!hasDirectory && !_store.Exists(part))
            {
                throw new InvalidDataException($"{archive} is empty.");
            }
        }, part => _files.InOneStep(identity, () => _files.Adopt(identity, part, target)));
        return (target, skipped);
    }

    private static bool IsSmall(CopyPlan plan) => plan.Size <= SmallSize && plan.Items.Count <= FewItems;

    private SailPath Run(Identity identity, CopyPlan plan, bool isMove, Action<FileTransfer>? onProgress)
    {
        MakeAside(
            new FileTransfer(identity.Name, plan.From, plan.To, plan.Size),
            (transfer, part) =>
            {
                foreach (CopyItem item in plan.Items)
                {
                    CopyItem(item, plan.Place(item, part), transfer, onProgress);
                }
            },
            part => _files.Complete(identity, plan, part, isMove),
            plan);
        return plan.To;
    }

    /// <summary>Makes something aside and gives it its name when it is complete. If anything goes wrong, nothing of it stays.</summary>
    private void MakeAside(FileTransfer transfer, Action<FileTransfer, SailPath> make, Action<SailPath> complete, CopyPlan? plan = null)
    {
        ImmutableInterlocked.Update(ref _running, static (running, added) => running.Add(added), transfer);
        SailPath? part = null;
        bool isComplete = false;
        try
        {
            if (plan is not null)
            {
                RequireRoom(plan);
            }

            part = CreatePlace(transfer.Target);
            make(transfer, part);
            lock (_store.SyncRoot)
            {
                complete(part);
            }

            isComplete = true;
        }
        catch (InvalidOperationException exception) when (exception is not ObjectDisposedException)
        {
            // Cosmos says this when a stick was pulled out.
            throw new IOException($"{transfer.Source} could not be read or written: the disk is gone.", exception);
        }
        finally
        {
            if (!isComplete && part is not null)
            {
                Discard(part);
            }

            ImmutableInterlocked.Update(ref _running, static (running, gone) => running.Remove(gone), transfer);
        }
    }

    private void CopyItem(CopyItem item, SailPath target, FileTransfer transfer, Action<FileTransfer>? onProgress)
    {
        if (item.IsDirectory)
        {
            _store.CreateDirectory(target);
            Watch(transfer, onProgress);
            return;
        }

        _store.WriteDirectly(target, []);
        byte[] buffer = PieceBuffers.Take();
        try
        {
            long position = 0;
            while (position < item.Size)
            {
                int count = _store.ReadAt(item.Path, position, buffer.AsSpan(0, (int)Math.Min(buffer.Length, item.Size - position)));
                if (count == 0)
                {
                    throw new IOException($"{item.Path} has changed while it was copied.");
                }

                _store.Append(target, buffer.AsSpan(0, count));
                position += count;
                transfer.Add(count);
                Watch(transfer, onProgress);

                // A lock is not fair: without a pause nobody else would get the disk.
                Thread.Sleep(1);
            }
        }
        finally
        {
            PieceBuffers.GiveBack(buffer);
        }
    }

    private void UnpackEntry(ArchiveEntry entry, Stream? contents, SailPath? alone, SailPath part, FileTransfer transfer, Action<FileTransfer>? onProgress)
    {
        SailPath target = alone ?? part;
        if (alone is null)
        {
            for (int i = 0; i < entry.Names.Count; i++)
            {
                target = target.Combine(entry.Names[i]);
                if (i < entry.Names.Count - 1 || entry.IsDirectory)
                {
                    _store.CreateDirectory(target);
                }
            }
        }

        if (contents is not null)
        {
            // The same name twice: the second one counts, as everywhere.
            _store.WriteDirectly(target, []);
            byte[] buffer = PieceBuffers.Take();
            try
            {
                long written = 0;
                while (contents.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false) is > 0 and int count)
                {
                    written += count;
                    if (entry.Size >= 0 && written > entry.Size)
                    {
                        throw new InvalidDataException($"{entry.Path} is larger than the archive says.");
                    }

                    RequireRoomFor(count, target);
                    _store.Append(target, buffer.AsSpan(0, count));
                    Watch(transfer, onProgress);
                    Thread.Sleep(1);
                }

                if (entry.Size >= 0 && written != entry.Size)
                {
                    throw new InvalidDataException($"{entry.Path} is not complete in the archive.");
                }
            }
            finally
            {
                PieceBuffers.GiveBack(buffer);
            }
        }

        Watch(transfer, onProgress);
    }

    /// <summary>A small archive can hold more than any disk. The system needs some room for itself.</summary>
    private void RequireRoomFor(int bytes, SailPath target)
    {
        const long KeptFree = 8 * 1024 * 1024;

        if (GetFreeSpace is { } getFree && !VolumeTable.Contains(target))
        {
            lock (_store.SyncRoot)
            {
                ulong wanted = (ulong)(bytes + KeptFree);
                if (getFree(wanted) < wanted)
                {
                    throw new IOException("There is not enough room for everything in the archive.");
                }
            }
        }
    }

    private static void Watch(FileTransfer transfer, Action<FileTransfer>? onProgress)
    {
        onProgress?.Invoke(transfer);
        if (transfer.IsCancelled)
        {
            throw new OperationCanceledException();
        }
    }

    /// <summary>A name aside on the disk where the copy will be, so that it only has to be renamed at the end.</summary>
    private SailPath CreatePlace(SailPath target)
    {
        string name = RandomNumberGenerator.GetHexString(16, lowercase: true);
        if (VolumeTable.Contains(target))
        {
            return target.Parent.Combine(PartPrefix + name);
        }

        _store.CreateDirectory(s_directory);
        return s_directory.Combine(name);
    }

    /// <summary>Better to say it now than after some minutes. Old versions of files go first.</summary>
    private void RequireRoom(CopyPlan plan)
    {
        if (GetFreeSpace is not { } getFree || VolumeTable.Contains(plan.To))
        {
            return;
        }

        lock (_store.SyncRoot)
        {
            while (getFree((ulong)plan.Size) is var free && free < (ulong)plan.Size)
            {
                // Without a chance the old versions stay.
                if (free + (ulong)_files.RoomOfHistory < (ulong)plan.Size || !_files.MakeRoom())
                {
                    throw new IOException(string.Create(
                        CultureInfo.InvariantCulture, $"There is not enough room: {ByteText.Format(plan.Size)} are needed, {ByteText.Format((long)free)} are free."));
                }
            }
        }
    }

    private void Discard(SailPath part)
    {
        try
        {
            lock (_store.SyncRoot)
            {
                if (_store.DirectoryExists(part))
                {
                    _store.DeleteDirectory(part);
                }
                else if (_store.FileExists(part))
                {
                    _store.DeleteFile(part);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // The disk is gone. On the system disk the next start removes it.
        }
    }
}
