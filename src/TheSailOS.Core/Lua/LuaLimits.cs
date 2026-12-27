namespace TheSailOS.Core.Lua;

/// <summary>When a script has to end: its user wants it, it takes the memory of the whole system, or somebody waits for it too long.</summary>
/// <param name="isInterrupted">Whether the user has asked it to stop.</param>
/// <param name="getFreeMemory">What is left for programs, in bytes.</param>
public sealed class LuaLimits(Func<bool> isInterrupted, Func<long> getFreeMemory)
{
    private const long Mebibyte = 1024 * 1024;

    /// <summary>What has to be left for the desktop and for ending the script.</summary>
    private const long LeastMemory = 24 * Mebibyte;

    /// <summary>What has to be left above the limit after collecting, or it would be needed again at once.</summary>
    private const long Distance = 8 * Mebibyte;

    /// <summary>One script gets three quarters of what was free.</summary>
    private readonly long _least = Math.Max(LeastMemory, getFreeMemory() / 4);
    private long _end = long.MaxValue;

    /// <summary>Why the script was ended, or <see langword="null"/>.</summary>
    public string? Reason { get; private set; }

    /// <summary>Somebody waits for what comes now.</summary>
    public void Begin(int milliseconds) => _end = Environment.TickCount64 + milliseconds;

    /// <summary>Nobody waits any more.</summary>
    public void End() => _end = long.MaxValue;

    /// <returns>Whether the script must not go on.</returns>
    public bool Check()
    {
        Reason ??= isInterrupted() ? "Interrupted."
            : Environment.TickCount64 > _end ? "The script takes too long."
            : HasTakenAll() ? "The script takes too much memory."
            : null;
        return Reason is not null;
    }

    private bool HasTakenAll()
    {
        if (getFreeMemory() >= _least)
        {
            return false;
        }

        GC.Collect();
        return getFreeMemory() < _least + Distance;
    }
}
