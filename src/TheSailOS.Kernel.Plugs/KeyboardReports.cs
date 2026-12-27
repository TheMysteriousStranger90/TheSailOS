namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Counts how often Alt and Shift were pressed together, from the interrupt of the keyboard. Cosmos only keeps the
/// last state, and after a pause a press and its release arrive within microseconds, so nobody else would see it.
/// </summary>
public static class KeyboardReports
{
    private static int s_switches;

    internal static bool IsAltDown { get; private set; }

    internal static bool IsShiftDown { get; private set; }

    /// <summary>Whether the keys were pressed once more since the last call.</summary>
    public static bool TakeSwitch()
    {
        if (Volatile.Read(ref s_switches) == 0)
        {
            return false;
        }

        Interlocked.Decrement(ref s_switches);
        return true;
    }

    internal static void SetAlt(bool isDown)
    {
        Count(isDown && !IsAltDown && IsShiftDown);
        IsAltDown = isDown;
    }

    internal static void SetShift(bool isDown)
    {
        Count(isDown && !IsShiftDown && IsAltDown);
        IsShiftDown = isDown;
    }

    private static void Count(bool isSwitch)
    {
        if (isSwitch)
        {
            Interlocked.Increment(ref s_switches);
        }
    }
}
