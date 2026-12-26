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
    internal Func<ulong>? GetFreeSpace { get; set; }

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

    private static bool IsSmall(CopyPlan plan) => plan.Size <= SmallSize && plan.Items.Count <= FewItems;

    private SailPath Run(Identity identity, CopyPlan plan, bool isMove, Action<FileTransfer>? onProgress)
    {
        var transfer = new FileTransfer(identity.Name, plan.From, plan.To, plan.Size);
        ImmutableInterlocked.Update(ref _running, static (running, added) => running.Add(added), transfer);
        SailPath? part = null;
        bool isComplete = false;
        try
        {
            RequireRoom(plan);
            part = CreatePlace(plan.To);
            foreach (CopyItem item in plan.Items)
            {
                CopyItem(item, plan.Place(item, part), transfer, onProgress);
            }

            lock (_store.SyncRoot)
            {
                _files.Complete(identity, plan, part, isMove);
            }

            isComplete = true;
            return plan.To;
        }
        catch (InvalidOperationException exception) when (exception is not ObjectDisposedException)
        {
            // Cosmos says this when a stick was pulled out.
            throw new IOException($"{plan.From} could not be copied: the disk is gone.", exception);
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
            while (getFree() < (ulong)plan.Size)
            {
                // Without a chance the old versions stay.
                if (getFree() + (ulong)_files.RoomOfHistory < (ulong)plan.Size || !_files.MakeRoom())
                {
                    throw new IOException(string.Create(
                        CultureInfo.InvariantCulture, $"There is not enough room: {ByteText.Format(plan.Size)} are needed, {ByteText.Format((long)getFree())} are free."));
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
