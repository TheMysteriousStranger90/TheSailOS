using Avalonia.Input;

namespace TheSailOS.Desktop.Remote;

/// <summary>
/// The keys as browsers call them, by their place on an English keyboard. So a shortcut is the same key in every language,
/// as at the machine itself; the letter that was typed comes separately.
/// </summary>
internal static class BrowserKeys
{
    private static readonly Dictionary<string, Key> s_keys = Create();

    /// <returns><see langword="null"/> for a key the desktop has no use for.</returns>
    public static Key? Find(string code) => s_keys.TryGetValue(code, out Key key) ? key : null;

    private static Dictionary<string, Key> Create()
    {
        var keys = new Dictionary<string, Key>(StringComparer.Ordinal)
        {
            ["Enter"] = Key.Enter, ["NumpadEnter"] = Key.Enter, ["Escape"] = Key.Escape, ["Backspace"] = Key.Back, ["Tab"] = Key.Tab,
            ["Space"] = Key.Space, ["CapsLock"] = Key.CapsLock, ["MetaLeft"] = Key.LWin, ["MetaRight"] = Key.RWin, ["ContextMenu"] = Key.Apps,
            ["ArrowLeft"] = Key.Left, ["ArrowRight"] = Key.Right, ["ArrowUp"] = Key.Up, ["ArrowDown"] = Key.Down,
            ["Home"] = Key.Home, ["End"] = Key.End, ["PageUp"] = Key.PageUp, ["PageDown"] = Key.PageDown, ["Insert"] = Key.Insert, ["Delete"] = Key.Delete,
            ["Minus"] = Key.OemMinus, ["Equal"] = Key.OemPlus, ["BracketLeft"] = Key.OemOpenBrackets, ["BracketRight"] = Key.OemCloseBrackets,
            ["Backslash"] = Key.OemPipe, ["IntlBackslash"] = Key.OemBackslash, ["Semicolon"] = Key.OemSemicolon, ["Quote"] = Key.OemQuotes,
            ["Backquote"] = Key.OemTilde, ["Comma"] = Key.OemComma, ["Period"] = Key.OemPeriod, ["Slash"] = Key.OemQuestion,
            ["NumpadAdd"] = Key.Add, ["NumpadSubtract"] = Key.Subtract, ["NumpadMultiply"] = Key.Multiply, ["NumpadDivide"] = Key.Divide, ["NumpadDecimal"] = Key.Decimal,

            // A phone knows no places, only letters.
            ["Unidentified"] = Key.None,
        };
        for (int i = 0; i < 26; i++)
        {
            keys.Add($"Key{(char)('A' + i)}", Key.A + i);
        }

        for (int i = 0; i < 10; i++)
        {
            keys.Add($"Digit{(char)('0' + i)}", Key.D0 + i);
            keys.Add($"Numpad{(char)('0' + i)}", Key.NumPad0 + i);
        }

        for (int i = 1; i <= 12; i++)
        {
            keys.Add("F" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), Key.F1 + i - 1);
        }

        return keys;
    }
}
