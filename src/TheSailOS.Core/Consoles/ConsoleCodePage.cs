namespace TheSailOS.Core.Consoles;

/// <summary>
/// Lets the console show more than ASCII. Cosmos draws a character with the glyph whose number is the lower byte
/// of its code, so there is room for 256 different ones. Everything written goes through <see cref="Encode(string)"/>,
/// which replaces a character by one that has the number of its glyph.
/// </summary>
public static class ConsoleCodePage
{
    private const int GlyphCount = 256;
    private const int FirstOwnSlot = 128;

    /// <summary>Private characters, which nothing else gives a meaning to.</summary>
    private const char Base = '\uE000';

    /// <summary>What the font of Cosmos has beyond ASCII, and where.</summary>
    private const string Available = "ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖ×ØÙÚÛÜÝÞßàáâãäåæçèéêëìíîïðñòóôõö÷øùúûüýþÿ«»°€…–‘’“”•·©®±§£¡¿";

    private const string LikeLatin = "АВЕЗКМНОРСТУХаеорсухЁё";
    private const string Latin = "ABE3KMHOPCTYXaeopcyxËë";

    private static readonly short[] s_places =
    [
        12, 13, 14, 15, 142, 143, 146, 128, 16, 144, 17, 18, 19, 22, 23, 24, 25, 165, 26, 27,
        28, 29, 153, 30, 31, 127, 158, 159, 154, 169, 224, 225, 133, 160, 131, 226, 132, 134, 145, 135,
        138, 130, 136, 137, 141, 161, 140, 139, 227, 164, 149, 162, 147, 228, 148, 246, 229, 151, 163, 150,
        129, 231, 232, 152, 174, 175, 248, 353, 354, 45, 349, 350, 351, 352, 7, 250, 3, 4, 241, 21,
        156, 173, 168,
    ];

    private static readonly Dictionary<char, char> s_codes = CreateCodes();

    /// <summary>Prepares a text for the console. Characters without a glyph become a question mark.</summary>
    public static string Encode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.AsSpan().IndexOfAnyExceptInRange('\0', '\x7F') < 0
            ? text
            : string.Create(text.Length, text, static (result, source) =>
            {
                for (int i = 0; i < result.Length; i++)
                {
                    result[i] = Encode(source[i]);
                }
            });
    }

    public static char Encode(char value) => value < FirstOwnSlot ? value : s_codes.GetValueOrDefault(value, '?');

    /// <summary>Makes the font for encoded text.</summary>
    /// <param name="original">The glyphs of the built-in font, 16 bytes each: 512 of them, ASCII first.</param>
    /// <returns>256 glyphs, or <see langword="null"/> if the built-in font is another one than expected.</returns>
    public static byte[]? CreateFont(byte[] original)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (original.Length != 2 * GlyphCount * DrawnGlyphs.Height)
        {
            return null;
        }

        byte[] font = original[..(GlyphCount * DrawnGlyphs.Height)];
        for (int i = 0; i < Available.Length; i++)
        {
            Array.Copy(original, s_places[i] * DrawnGlyphs.Height, font, (byte)s_codes[Available[i]] * DrawnGlyphs.Height, DrawnGlyphs.Height);
        }

        foreach ((char letter, byte[] rows) in DrawnGlyphs.All)
        {
            rows.CopyTo(font, (byte)s_codes[letter] * DrawnGlyphs.Height);
        }

        return font;
    }

    private static Dictionary<char, char> CreateCodes()
    {
        var codes = new Dictionary<char, char>();
        foreach (char character in Available.Concat(DrawnGlyphs.All.Keys))
        {
            codes.Add(character, (char)(Base + FirstOwnSlot + codes.Count));
        }

        for (int i = 0; i < LikeLatin.Length; i++)
        {
            char latin = Latin[i];
            codes.Add(LikeLatin[i], latin < FirstOwnSlot ? latin : codes[latin]);
        }

        // A space that must not break looks like any other.
        codes.Add('\u00A0', ' ');
        return codes;
    }
}
