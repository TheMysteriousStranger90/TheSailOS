namespace TheSailOS.Core.Input;

/// <summary>The layouts of the system. Their order is the order in which Alt+Shift goes through them.</summary>
public static class KeyboardLayouts
{
    /// <summary>
    /// The scan codes of the keys in reading order: the digit row from the key left of 1, the three letter rows,
    /// and last the key that only European keyboards have between Shift and Z.
    /// </summary>
    private static readonly byte[] s_scanCodes =
    [
        0x29, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D,
        0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B,
        0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2B,
        0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x56,
    ];

    private const string EnglishNormal = @"`1234567890-=qwertyuiop[]asdfghjkl;'\zxcvbnm,./\";
    private const string EnglishShifted = "~!@#$%^&*()_+QWERTYUIOP{}ASDFGHJKL:\"|ZXCVBNM<>?|";

    private const string ItalianNormal = @"\1234567890'ìqwertyuiopè+asdfghjklòàùzxcvbnm,.-<";

    public static KeyboardLayoutDefinition English { get; } = Create("en", "English (US)", EnglishNormal, EnglishShifted);

    /// <summary>
    /// The right Alt key types what the English layout would. Without it nobody could write <c>|</c> or
    /// <c>$name</c> in the shell.
    /// </summary>
    public static KeyboardLayoutDefinition Russian { get; } = Create(
        "ru",
        "Russian",
        @"ё1234567890-=йцукенгшщзхъфывапролджэ\ячсмитьбю.\",
        "Ё!\"№;%:?*()_+ЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭ/ЯЧСМИТЬБЮ,/",
        EnglishNormal,
        EnglishShifted);

    public static KeyboardLayoutDefinition Italian { get; } = Create(
        "it",
        "Italian",
        ItalianNormal,
        "|!\"£$%&/()=?^QWERTYUIOPé*ASDFGHJKLç°§ZXCVBNM;:_>",
        OnKeys("5eè'ì+òà", "€€[`~]@#"),
        OnKeys("è+", "{}"));

    public static IReadOnlyList<KeyboardLayoutDefinition> All { get; } = [English, Russian, Italian];

    public static KeyboardLayoutDefinition? Find(string code) =>
        All.FirstOrDefault(layout => layout.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

    private static KeyboardLayoutDefinition Create(
        string code, string name, string normal, string shifted, string? third = null, string? thirdShifted = null)
    {
        return new KeyboardLayoutDefinition(
            code, name, [.. s_scanCodes.Select((scanCode, i) => new KeyDefinition(scanCode, normal[i], shifted[i], At(third, i), At(thirdShifted, i)))]);

        static char At(string? row, int index) => row?[index] ?? '\0';
    }

    /// <summary>The row of an Italian keyboard on which only some keys, named by what they type alone, have a meaning.</summary>
    private static string OnKeys(string keys, string characters) =>
        string.Concat(ItalianNormal.Select(key => keys.Contains(key, StringComparison.Ordinal) ? characters[keys.IndexOf(key, StringComparison.Ordinal)] : '\0'));
}
