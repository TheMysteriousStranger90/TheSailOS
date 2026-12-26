namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Tells the kernel about every report of a mouse. Cosmos only keeps the last state, and after a pause, for example
/// for a garbage collection, several reports arrive within microseconds: a whole click would never be seen.
/// </summary>
public static class MouseReports
{
    /// <summary>
    /// Called after each report, when <c>MouseManager</c> has the new state. Runs in an interrupt: it must not wait,
    /// throw or make objects.
    /// </summary>
    public static Action? Arrived { get; set; }

    internal static bool IsMiddleButtonDown { get; set; }
}
