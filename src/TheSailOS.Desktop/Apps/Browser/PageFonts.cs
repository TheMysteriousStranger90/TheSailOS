using System.Text;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using TheSailOS.Core.Applications.Web;

namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>
/// The fonts of web pages: Lora, JetBrains Mono for code, and Inter for characters they do not have. A page has
/// thousands of words, so they are measured letter by letter with a table instead of the layout of Avalonia.
/// </summary>
internal sealed class PageFonts : ITextMeasurer
{
    /// <summary>Leans letters to the right, because there is no font with slanted ones.</summary>
    private static readonly Matrix s_slant = new(1, 0, -0.2, 1, 0, 0);

    private readonly FontTable _regular = new("fonts:Sail#Lora", FontWeight.Normal);
    private readonly FontTable _bold = new("fonts:Sail#Lora", FontWeight.SemiBold);
    private readonly FontTable _monospace = new("fonts:Sail#JetBrains Mono", FontWeight.Normal);

    /// <summary>Made on the UI thread, used by all.</summary>
    public static PageFonts Instance { get; } = new();

    public double Measure(ReadOnlySpan<char> text, TextStyle style)
    {
        FontTable table = GetTable(style);
        double width = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            width += table.Find(rune).Advance;
        }

        return width * style.Size;
    }

    public double GetAscent(TextStyle style) => GetTable(style).Ascent * style.Size;

    public double GetDescent(TextStyle style) => GetTable(style).Descent * style.Size;

    /// <summary>Makes the pieces of a text that can be drawn, one for each font.</summary>
    public IReadOnlyList<GlyphRun> Create(string text, TextStyle style, Point origin)
    {
        FontTable table = GetTable(style);
        var runs = new List<GlyphRun>();
        var glyphs = new List<GlyphInfo>();
        GlyphTypeface? typeface = null;
        double x = origin.X;
        double start = x;
        int index = 0;
        int first = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            Letter letter = table.Find(rune);
            if (letter.Typeface is not null && letter.Typeface != typeface)
            {
                Finish();
                (typeface, start, first) = (letter.Typeface, x, index);
            }

            if (letter.Typeface is not null)
            {
                glyphs.Add(new GlyphInfo(letter.Glyph, index - first, letter.Advance * style.Size));
                x += letter.Advance * style.Size;
            }

            index += rune.Utf16SequenceLength;
        }

        Finish();
        return runs;

        void Finish()
        {
            if (glyphs.Count > 0)
            {
                runs.Add(new GlyphRun(typeface!, style.Size, text.AsMemory(first, index - first), glyphs.ToArray(), new Point(start, origin.Y)));
                glyphs.Clear();
            }
        }
    }

    /// <summary>The transformation for slanted letters that stand on a line.</summary>
    public static Matrix GetSlant(double baseline) => Matrix.CreateTranslation(0, -baseline) * s_slant * Matrix.CreateTranslation(0, baseline);

    private FontTable GetTable(TextStyle style) => style.IsMonospace ? _monospace : style.IsBold ? _bold : _regular;

    /// <param name="Typeface">The font that has it, or <see langword="null"/> if none does.</param>
    /// <param name="Glyph">Its number in this font.</param>
    /// <param name="Advance">Its width in relation to the size of the font.</param>
    private sealed record Letter(GlyphTypeface? Typeface, ushort Glyph, double Advance);

    private sealed class FontTable
    {
        private const int DirectCount = 0x500;

        private static readonly Letter s_none = new(null, 0, 0);

        private readonly GlyphTypeface _typeface;
        private readonly GlyphTypeface _other;

        /// <summary>Filled when they are needed. Two threads may both do it, with the same result.</summary>
        private readonly Letter?[] _direct = new Letter?[DirectCount];

        public FontTable(string family, FontWeight weight)
        {
            _typeface = new Typeface(family, FontStyle.Normal, weight).GlyphTypeface;
            _other = new Typeface("fonts:Inter#Inter", FontStyle.Normal, weight).GlyphTypeface;
            double height = _typeface.Metrics.DesignEmHeight;
            Ascent = -_typeface.Metrics.Ascent / height;
            Descent = _typeface.Metrics.Descent / height;
        }

        public double Ascent { get; }

        public double Descent { get; }

        public Letter Find(Rune rune)
        {
            if (rune.Value >= DirectCount)
            {
                return Search(rune);
            }

            // Reading and writing a reference is one step, so no lock is needed.
            return Volatile.Read(ref _direct[rune.Value]) ?? Remember(rune);
        }

        private Letter Remember(Rune rune)
        {
            Letter found = Search(rune);
            Volatile.Write(ref _direct[rune.Value], found);
            return found;
        }

        private Letter Search(Rune rune)
        {
            // A space that does not break is drawn like any other.
            int code = rune.Value is 0xA0 or 0x202F or 0x2009 ? ' ' : rune.Value;
            return Rune.IsControl(rune) ? s_none : Look(_typeface, code) ?? Look(_other, code) ?? s_none;
        }

        private static Letter? Look(GlyphTypeface typeface, int code) =>
            typeface.CharacterToGlyphMap.TryGetGlyph(code, out ushort glyph) && glyph > 0 && typeface.TryGetHorizontalGlyphAdvance(glyph, out ushort advance)
                ? new Letter(typeface, glyph, (double)advance / typeface.Metrics.DesignEmHeight)
                : null;
    }
}
