using System.Text;

namespace TheSailOS.Core.Applications.Web;

/// <summary>
/// Turns the bytes of a page into text. The kernel knows only Unicode, so the old encodings that are still used are here.
/// </summary>
public static class PageText
{
    /// <summary>How far into a page its encoding may stand.</summary>
    private const int SearchLength = 2048;

    /// <summary>The characters from 128 on.</summary>
    internal const string Windows1252 = "€\uFFFD‚ƒ„…†‡ˆ‰Š‹Œ\uFFFDŽ\uFFFD\uFFFD‘’“”•–—˜™š›œ\uFFFDžŸ\u00A0¡¢£¤¥¦§¨©ª«¬\u00AD®¯°±²³´µ¶·¸¹º»¼½¾¿ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖ×ØÙÚÛÜÝÞßàáâãäåæçèéêëìíîïðñòóôõö÷øùúûüýþÿ";

    private const string Windows1251 = "ЂЃ‚ѓ„…†‡€‰Љ‹ЊЌЋЏђ‘’“”•–—\uFFFD™љ›њќћџ\u00A0ЎўЈ¤Ґ¦§Ё©Є«¬\u00AD®Ї°±Ііґµ¶·ё№є»јЅѕїАБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдежзийклмнопрстуфхцчшщъыьэюя";

    private const string Koi8 = "─│┌┐└┘├┤┬┴┼▀▄█▌▐░▒▓⌠■∙√≈≤≥\u00A0⌡°²·÷═║╒ёє╔ії╗╘╙╚╛ґ╝╞╟╠╡ЁЄ╣ІЇ╦╧╨╩╪Ґ╬©юабцдефгхийклмнопярстужвьызшэщчъЮАБЦДЕФГХИЙКЛМНОПЯРСТУЖВЬЫЗШЭЩЧЪ";

    private const string Latin9 = "\u0080\u0081\u0082\u0083\u0084\u0085\u0086\u0087\u0088\u0089\u008A\u008B\u008C\u008D\u008E\u008F\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009A\u009B\u009C\u009D\u009E\u009F\u00A0¡¢£€¥Š§š©ª«¬\u00AD®¯°±²³Žµ¶·ž¹º»ŒœŸ¿ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖ×ØÙÚÛÜÝÞßàáâãäåæçèéêëìíîïðñòóôõö÷øùúûüýþÿ";

    /// <param name="bytes">The page.</param>
    /// <param name="contentType">What the server says about it, which counts more than what stands in the page.</param>
    public static string Decode(ReadOnlySpan<byte> bytes, string contentType)
    {
        ReadOnlySpan<byte> mark = [0xEF, 0xBB, 0xBF];
        if (bytes.StartsWith(mark))
        {
            return Encoding.UTF8.GetString(bytes[mark.Length..]);
        }

        if (bytes.Length >= 2 && (bytes[0], bytes[1]) is (0xFF, 0xFE) or (0xFE, 0xFF))
        {
            return (bytes[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(bytes[2..]);
        }

        string head = Encoding.Latin1.GetString(bytes[..Math.Min(bytes.Length, SearchLength)]);
        return (FindName(contentType) ?? FindName(head)) switch
        {
            "windows-1251" or "cp1251" or "cp-1251" or "x-cp1251" => Translate(bytes, Windows1251),
            "koi8-r" or "koi8-u" or "koi8" => Translate(bytes, Koi8),
            "iso-8859-15" => Translate(bytes, Latin9),
            "windows-1252" or "iso-8859-1" or "latin1" or "us-ascii" or "ascii" => Translate(bytes, Windows1252),
            _ => Encoding.UTF8.GetString(bytes),
        };
    }

    private static string Translate(ReadOnlySpan<byte> bytes, string upperHalf)
    {
        var text = new StringBuilder(bytes.Length);
        foreach (byte value in bytes)
        {
            text.Append(value < 0x80 ? (char)value : upperHalf[value - 0x80]);
        }

        return text.ToString();
    }

    /// <summary>Finds <c>charset=...</c>, in a header or in a page.</summary>
    private static string? FindName(string text)
    {
        const string Mark = "charset=";
        int start = text.IndexOf(Mark, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return null;
        }

        string rest = text[(start + Mark.Length)..].TrimStart(' ', '"', '\'');
        int end = 0;
        while (end < rest.Length && (char.IsAsciiLetterOrDigit(rest[end]) || rest[end] is '-' or '_'))
        {
            end++;
        }

#pragma warning disable CA1308 // The usual names have small letters.
        return end > 0 ? rest[..end].ToLowerInvariant() : null;
#pragma warning restore CA1308
    }
}
