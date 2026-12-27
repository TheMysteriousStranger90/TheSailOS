namespace TheSailOS.Core.Storage;

/// <summary>
/// Knows how much room is left without asking the disk each time: Cosmos counts by reading the whole table of a FAT volume,
/// a second for 4 GiB, while nobody else can use the disk. So the last count is kept, and what was written since then is
/// subtracted. What was deleted does not count before the next look, which comes when there seems to be too little.
/// </summary>
public sealed class SpaceMeter(DiskStore store, IDiskControl disks)
{
    /// <summary>With less than this left over the disk is asked.</summary>
    private const ulong Reserve = 64 * 1024 * 1024;
    private const long RecentMilliseconds = 60_000;

    private VolumeSpace? _last;
    private long _writtenThen;
    private long _changesThen;
    private long _countedAt;

    /// <summary>Asks the disk. For people who want to know it exactly.</summary>
    /// <exception cref="IOException">The volume does not report its size.</exception>
    public VolumeSpace Count()
    {
        lock (store.SyncRoot)
        {
            (_writtenThen, _changesThen) = (store.WrittenBytes, store.Changes);
            _last = disks.GetSpace();
            _countedAt = Environment.TickCount64;
            return _last;
        }
    }

    /// <summary>For displays that ask again and again. What somebody has deleted may be missing for a minute.</summary>
    /// <exception cref="IOException">The volume does not report its size.</exception>
    public VolumeSpace GetRecent()
    {
        lock (store.SyncRoot)
        {
            return _last is null || (store.Changes != _changesThen && Environment.TickCount64 - _countedAt > RecentMilliseconds)
                ? Count()
                : _last with { Free = Estimate(_last) };
        }
    }

    /// <summary>The free space, exactly if it could be too little.</summary>
    /// <param name="wanted">What somebody wants to write.</param>
    /// <exception cref="IOException">The volume does not report its size.</exception>
    public ulong GetFree(ulong wanted)
    {
        lock (store.SyncRoot)
        {
            return _last is { } last && Estimate(last) is var free && free >= wanted + Reserve ? free : Count().Free;
        }
    }

    private ulong Estimate(VolumeSpace last) => last.Free - Math.Min(last.Free, (ulong)(store.WrittenBytes - _writtenThen));
}
