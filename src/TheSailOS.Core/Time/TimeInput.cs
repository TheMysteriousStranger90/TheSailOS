using System.Globalization;

namespace TheSailOS.Core.Time;

/// <summary>Date and time as users type them.</summary>
public static class TimeInput
{
    private static readonly string[] s_formats = ["yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss"];

    public static bool TryParse(string text, out DateTime local) =>
        DateTime.TryParseExact(text, s_formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out local);
}
