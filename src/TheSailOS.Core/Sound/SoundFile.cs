using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Sound;

/// <summary>
/// A sound file that is read while it plays. The card must never wait for the disk, which may be busy with something else,
/// so a process keeps some seconds in memory. It ends by itself when nobody listens any more.
/// </summary>
internal sealed class SoundFile : ISoundData
{
    /// <summary>It lasts for three seconds of a CD.</summary>
    private const int PieceSize = PieceBuffers.Size;
    private const int Pieces = 3;

    /// <summary>Smaller files stay in memory.</summary>
    private const int SmallFile = 1024 * 1024;
    private const long IdleMilliseconds = 5000;
    private static readonly TimeSpan s_look = TimeSpan.FromMilliseconds(200);

    private readonly object _lock = new();
    private readonly FileReader _file;
    private readonly ProcessTable _processes;
    private readonly Piece[] _pieces = [new(), new(), new()];
    private long _wanted;
    private long _lastUse;
    private bool _isReading;
    private volatile bool _isBroken;

    private SoundFile(FileReader file, ProcessTable processes)
    {
        _file = file;
        _processes = processes;
    }

    public long Length => _file.Length;

    public bool IsBroken => _isBroken;

    public static ISoundData Open(FileReader file, ProcessTable processes)
    {
        if (file.Length > SmallFile)
        {
            var sound = new SoundFile(file, processes);

            // It can begin at once.
            sound.TryGet(0, []);
            return sound;
        }

        byte[] bytes = new byte[file.Length];
        return new SoundMemory(bytes[..file.Read(0, bytes)]);
    }

    public int Read(long offset, Span<byte> target) => _file.Read(offset, target);

    public bool TryGet(long offset, Span<byte> target)
    {
        bool isStart = false;
        bool isThere = true;
        lock (_lock)
        {
            _lastUse = Environment.TickCount64;
            if (_wanted != offset / PieceSize)
            {
                _wanted = offset / PieceSize;
                Monitor.PulseAll(_lock);
            }

            if (!_isReading && !_isBroken)
            {
                _isReading = isStart = true;
            }

            while (target.Length > 0)
            {
                Piece? piece = Array.Find(_pieces, piece => piece.Index == offset / PieceSize);
                int start = (int)(offset % PieceSize);
                if (piece is null || start >= piece.Count)
                {
                    isThere = false;
                    break;
                }

                int count = Math.Min(target.Length, piece.Count - start);
                piece.Bytes.AsSpan(start, count).CopyTo(target);
                target = target[count..];
                offset += count;
            }
        }

        if (isStart)
        {
            StartReading();
        }

        return isThere;
    }

    private void StartReading()
    {
        try
        {
            _processes.Start("music", Identity.SystemName, ProcessKind.Service, KeepReading);
        }
        catch (InvalidOperationException)
        {
            // There is no memory for a thread now. The next question tries it again.
            lock (_lock)
            {
                _isReading = false;
            }
        }
    }

    private void KeepReading(SailProcess process)
    {
        while (true)
        {
            Piece? free = null;
            long next = 0;
            lock (_lock)
            {
                while (!_isBroken && (free = FindWork(out next)) is null && !process.IsCancelled && Environment.TickCount64 - _lastUse < IdleMilliseconds)
                {
                    Monitor.Wait(_lock, s_look);
                }

                if (free is null || process.IsCancelled)
                {
                    GiveBack();
                    _isReading = false;
                    return;
                }

                free.Index = -1;
                free.Bytes ??= PieceBuffers.Take();
            }

            int count = Fill(next, free.Bytes);
            lock (_lock)
            {
                (free.Count, free.Index) = (count, next);

                // Shorter than it was when it was opened: what is missing will never come.
                _isBroken |= count < Math.Min(PieceSize, Length - (next * PieceSize));
            }
        }
    }

    /// <summary>The next piece that is missing, and where it can go.</summary>
    private Piece? FindWork(out long next)
    {
        for (next = _wanted; next < _wanted + Pieces && next * PieceSize < Length; next++)
        {
            long index = next;
            if (!Array.Exists(_pieces, piece => piece.Index == index))
            {
                return Array.Find(_pieces, piece => piece.Index < _wanted || piece.Index >= _wanted + Pieces);
            }
        }

        return null;
    }

    private int Fill(long index, byte[] buffer)
    {
        try
        {
            return _file.Read(index * PieceSize, buffer);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Deleted, or the stick was pulled out.
            return 0;
        }
    }

    private void GiveBack()
    {
        foreach (Piece piece in _pieces)
        {
            if (piece.Bytes is { } bytes)
            {
                PieceBuffers.GiveBack(bytes);
            }

            (piece.Index, piece.Bytes, piece.Count) = (-1, null, 0);
        }
    }

    private sealed class Piece
    {
        public long Index { get; set; } = -1;

        public byte[]? Bytes { get; set; }

        public int Count { get; set; }
    }
}
