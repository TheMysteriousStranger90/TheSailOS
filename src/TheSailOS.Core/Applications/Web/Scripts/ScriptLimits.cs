using Jint;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>
/// Ends a script that runs too long or takes the memory of the whole system. The engine asks it again and again. Scripts
/// cannot catch what it throws.
/// </summary>
internal sealed class ScriptLimits(Func<long> getFreeMemory, CancellationToken cancellation) : Constraint
{
    /// <summary>Between two looks a script may make this many large arrays.</summary>
    private const int ChecksForLook = 16;

    /// <summary>What has to be left for the desktop and for leaving the page.</summary>
    private const long LeastMemory = 48 * 1024 * 1024;

    /// <summary>What has to be left above the limit after collecting. Everything stands still for that, so it must not be needed again at once.</summary>
    private const long Distance = 16 * 1024 * 1024;

    /// <summary>One page gets half of what was free. With more the collector needs seconds, although there is still room.</summary>
    private readonly long _least = Math.Max(LeastMemory, getFreeMemory() / 2);

    private int _checks;
    private long _end = long.MaxValue;
    private long _pausedAt;

    /// <summary>A new piece of work begins.</summary>
    public void Begin(int milliseconds) => _end = Environment.TickCount64 + milliseconds;

    /// <summary>The script waits for the reader. That does not count.</summary>
    public void Pause() => _pausedAt = Environment.TickCount64;

    public void Resume() => _end += Environment.TickCount64 - _pausedAt;

    public override void Check()
    {
        _checks++;
        if (_checks % ChecksForLook == 0)
        {
            CheckTime();
            CheckMemory();
        }
    }

    /// <summary>The engine starts again with each function that is called from outside. Here one piece of work may call many.</summary>
    public override void Reset()
    {
    }

    /// <exception cref="ScriptStoppedException">It must not go on.</exception>
    public void CheckTime()
    {
        if (cancellation.IsCancellationRequested)
        {
            throw new ScriptStoppedException("The page was closed.");
        }

        if (Environment.TickCount64 > _end)
        {
            throw new ScriptStoppedException("The script takes too long.");
        }
    }

    /// <exception cref="ScriptStoppedException">It must not go on.</exception>
    public void CheckMemory()
    {
        if (HasTakenAll())
        {
            throw new ScriptStoppedException("The script takes too much memory.");
        }
    }

    /// <summary>Whether the page has used up the memory. It is only free again when its scripts are gone.</summary>
    public bool HasTakenAll()
    {
        if (getFreeMemory() >= _least)
        {
            return false;
        }

        GC.Collect();
        return getFreeMemory() < _least + Distance;
    }
}
