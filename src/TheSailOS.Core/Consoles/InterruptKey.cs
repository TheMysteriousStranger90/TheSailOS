namespace TheSailOS.Core.Consoles;

/// <summary>Ctrl+C, which ends what is running.</summary>
public static class InterruptKey
{
    /// <summary>
    /// Whether a key is Ctrl+C. The right Alt key arrives as Ctrl and Alt together and types characters: with the Russian
    /// layout it gives an English c.
    /// </summary>
    public static bool IsPressed(ConsoleKeyInfo key) =>
        key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control) && !key.Modifiers.HasFlag(ConsoleModifiers.Alt);
}
