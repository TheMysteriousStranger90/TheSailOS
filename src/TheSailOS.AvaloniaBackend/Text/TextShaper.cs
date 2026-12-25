using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;
using Avalonia.Platform;

namespace TheSailOS.AvaloniaBackend.Text;

/// <summary>
/// Maps each character to one glyph and its width, and moves pairs such as "AV" together. Enough for Latin,
/// Cyrillic and Greek; there are no ligatures and no joining of Arabic or Indic letters.
/// </summary>
internal sealed class TextShaper : ITextShaperImpl
{
    public ITextShaperTypeface CreateTypeface(GlyphTypeface glyphTypeface) => new ShaperTypeface(glyphTypeface);

    public ShapedBuffer ShapeText(ReadOnlyMemory<char> text, TextShaperOptions options)
    {
        GlyphTypeface typeface = options.GlyphTypeface;
        double scale = options.FontRenderingEmSize / typeface.Metrics.DesignEmHeight;
        ReadOnlySpan<char> characters = text.Span;
        var glyphs = new List<GlyphInfo>(characters.Length);
        bool isKerned = options.FontFeatures?.Any(feature => feature is { Tag: "kern", Value: 0 }) != true;
        KerningTable? kerning = isKerned ? (typeface.TextShaperTypeface as ShaperTypeface)?.Kerning : null;

        for (int index = 0; index < characters.Length;)
        {
            Codepoint codepoint = Codepoint.ReadAt(characters, index, out int count);
            if (codepoint.Value == '\r' && index + 1 < characters.Length && characters[index + 1] == '\n')
            {
                count = 2;
            }

            glyphs.Add(Shape(codepoint, index, typeface, scale, options));
            index += count;
            if (kerning is not null && glyphs.Count > 1)
            {
                Kern(glyphs, kerning, scale);
            }
        }

        // Avalonia expects the glyphs of a right-to-left run from left to right.
        if ((options.BidiLevel & 1) == 1)
        {
            glyphs.Reverse();
        }

        var buffer = new ShapedBuffer(text, glyphs.Count, typeface, options.FontRenderingEmSize, options.BidiLevel);
        for (int i = 0; i < glyphs.Count; i++)
        {
            buffer[i] = glyphs[i];
        }

        return buffer;
    }

    /// <summary>Changes the width of the last but one glyph for the last one.</summary>
    private static void Kern(List<GlyphInfo> glyphs, KerningTable kerning, double scale)
    {
        GlyphInfo left = glyphs[^2];
        short adjustment = left.GlyphAdvance > 0 ? kerning.Get(left.GlyphIndex, glyphs[^1].GlyphIndex) : (short)0;
        if (adjustment != 0)
        {
            glyphs[^2] = new GlyphInfo(left.GlyphIndex, left.GlyphCluster, left.GlyphAdvance + (adjustment * scale), left.GlyphOffset);
        }
    }

    private static GlyphInfo Shape(Codepoint codepoint, int cluster, GlyphTypeface typeface, double scale, TextShaperOptions options)
    {
        if (codepoint.Value == '\t')
        {
            ushort space = typeface.CharacterToGlyphMap[' '];
            double width = options.IncrementalTabWidth > 0 ? options.IncrementalTabWidth : 4 * Advance(typeface, space) * scale;
            return new GlyphInfo(space, cluster, width);
        }

        if (codepoint.IsBreakChar || codepoint.IsDefaultIgnorable)
        {
            return new GlyphInfo(typeface.CharacterToGlyphMap[' '], cluster, 0);
        }

        ushort glyph = typeface.CharacterToGlyphMap[(int)codepoint.Value];
        return new GlyphInfo(glyph, cluster, (Advance(typeface, glyph) * scale) + options.LetterSpacing);
    }

    private static int Advance(GlyphTypeface typeface, ushort glyph) =>
        typeface.TryGetHorizontalGlyphAdvance(glyph, out ushort advance) ? advance : 0;

    private sealed class ShaperTypeface(GlyphTypeface typeface) : ITextShaperTypeface
    {
        public KerningTable Kerning => field ??= new KerningTable(typeface.PlatformTypeface);

        public void Dispose()
        {
        }
    }
}
