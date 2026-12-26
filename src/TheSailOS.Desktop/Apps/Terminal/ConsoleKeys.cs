using Avalonia.Input;

namespace TheSailOS.Desktop.Apps.Terminal;

/// <summary>Turns the keys of Avalonia into those of a console.</summary>
internal static class ConsoleKeys
{
    private static readonly Dictionary<Key, (ConsoleKey Key, char Character)> s_special = new()
    {
        [Key.Enter] = (ConsoleKey.Enter, '\r'),
        [Key.Back] = (ConsoleKey.Backspace, '\b'),
        [Key.Tab] = (ConsoleKey.Tab, '\t'),
        [Key.Escape] = (ConsoleKey.Escape, '\x1B'),
        [Key.Delete] = (ConsoleKey.Delete, '\0'),
        [Key.Insert] = (ConsoleKey.Insert, '\0'),
        [Key.Up] = (ConsoleKey.UpArrow, '\0'),
        [Key.Down] = (ConsoleKey.DownArrow, '\0'),
        [Key.Left] = (ConsoleKey.LeftArrow, '\0'),
        [Key.Right] = (ConsoleKey.RightArrow, '\0'),
        [Key.Home] = (ConsoleKey.Home, '\0'),
        [Key.End] = (ConsoleKey.End, '\0'),
        [Key.PageUp] = (ConsoleKey.PageUp, '\0'),
        [Key.PageDown] = (ConsoleKey.PageDown, '\0'),
    };

    /// <summary>For keys that type nothing, and for letters with Ctrl.</summary>
    /// <returns><see langword="null"/> for a key that arrives as text.</returns>
    public static ConsoleKeyInfo? FromKey(Key key, KeyModifiers modifiers)
    {
        bool isControl = modifiers.HasFlag(KeyModifiers.Control);
        bool isAlt = modifiers.HasFlag(KeyModifiers.Alt);
        bool isShift = modifiers.HasFlag(KeyModifiers.Shift);
        if (s_special.TryGetValue(key, out (ConsoleKey Key, char Character) special))
        {
            return new ConsoleKeyInfo(special.Character, special.Key, isShift, isAlt, isControl);
        }

        // Ctrl and Alt together are the right Alt key, which types characters.
        return isControl && !isAlt && key is >= Key.A and <= Key.Z
            ? new ConsoleKeyInfo((char)(key - Key.A + 1), ConsoleKey.A + (key - Key.A), isShift, alt: false, control: true)
            : null;
    }

    public static ConsoleKeyInfo FromCharacter(char character) => character switch
    {
        '\n' or '\r' => new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false),
        '\t' => new ConsoleKeyInfo('\t', ConsoleKey.Tab, false, false, false),
        ' ' => new ConsoleKeyInfo(' ', ConsoleKey.Spacebar, false, false, false),
        >= '0' and <= '9' => new ConsoleKeyInfo(character, ConsoleKey.D0 + (character - '0'), false, false, false),
        _ when char.IsAsciiLetter(character) =>
            new ConsoleKeyInfo(character, ConsoleKey.A + (char.ToUpperInvariant(character) - 'A'), char.IsAsciiLetterUpper(character), false, false),
        _ => new ConsoleKeyInfo(character, ConsoleKey.None, false, false, false),
    };
}
