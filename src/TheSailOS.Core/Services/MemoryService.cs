using System.Diagnostics;
using TheSailOS.Core.Processes;

namespace TheSailOS.Core.Services;

/// <summary>
/// Runs the collector from time to time. Cosmos itself does it only when no memory is left, and then it is too
/// late: the free pieces are small and scattered, large images and new stacks find no place any more.
/// Everything stands still during a collection, for up to 300 ms and with the interrupts off, so it waits for a quiet
/// moment as long as there is memory.
/// </summary>
/// <param name="probe">Knows the free memory.</param>
/// <param name="isPlaying">Whether a sound is playing, which would stutter.</param>
/// <param name="collect">Runs the collector.</param>
public sealed class MemoryService(ISystemProbe probe, Func<bool> isPlaying, Action collect) : SystemService
{
    private const long Mebibyte = 1024 * 1024;

    /// <summary>So much new memory makes a collection worthwhile.</summary>
    private const long EnoughGarbage = 24 * Mebibyte;

    /// <summary>With so much a short break of the user has to do.</summary>
    private const long MuchGarbage = 48 * Mebibyte;

    /// <summary>So much makes it necessary, whatever the user is doing.</summary>
    private const long TooMuchGarbage = 96 * Mebibyte;
    private const long LittleFreeMemory = 40 * Mebibyte;

    /// <summary>Longer than people take between two clicks, even if they read something first.</summary>
    private const long LongBreakMilliseconds = 4000;
    private const long ShortBreakMilliseconds = 1000;
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromMilliseconds(500);

    private long _lastActivity = long.MinValue / 2;
    private long _collectedAt;

    public override string Name => "memory";

    public override string Description => "Frees unused memory at a quiet moment";

    /// <summary>How long everything stood still at most.</summary>
    public TimeSpan LongestPause { get; private set; }

    /// <summary>The user is moving the mouse or typing.</summary>
    public void NoteActivity() => Volatile.Write(ref _lastActivity, Environment.TickCount64);

    public override void Run(SailProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);
        _collectedAt = GC.GetTotalAllocatedBytes();
        while (process.Sleep(s_checkInterval))
        {
            Check(GC.GetTotalAllocatedBytes(), Environment.TickCount64);
        }
    }

    /// <param name="allocated">All memory asked for since the start, in bytes.</param>
    /// <param name="now">The time of <see cref="Environment.TickCount64"/>.</param>
    internal void Check(long allocated, long now)
    {
        long garbage = allocated - _collectedAt;
        bool isQuiet = !isPlaying() && now - Volatile.Read(ref _lastActivity) >= (garbage > MuchGarbage ? ShortBreakMilliseconds : LongBreakMilliseconds);
        if (garbage > TooMuchGarbage || (garbage > EnoughGarbage && (isQuiet || probe.FreeMemory < LittleFreeMemory)))
        {
            long start = Stopwatch.GetTimestamp();
            collect();
            LongestPause = TimeSpan.FromTicks(Math.Max(LongestPause.Ticks, Stopwatch.GetElapsedTime(start).Ticks));
            _collectedAt = allocated;
        }
    }
}
