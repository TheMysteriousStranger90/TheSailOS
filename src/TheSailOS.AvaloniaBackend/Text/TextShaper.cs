using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;
using Avalonia.Platform;

namespace TheSailOS.AvaloniaBackend.Text;

/// <summary>
/// Maps each character to one glyph and its width. Enough for Latin, Cyrillic and Greek; there is no
/// kerning, no ligatures and no joining of Arabic or Indic letters.
/// </summary>
internal sealed class TextShaper : ITextShaperImpl
{
    public ITextShaperTypeface CreateTypeface(GlyphTypeface glyphTypeface) => new ShaperTypeface();

    public ShapedBuffer ShapeText(ReadOnlyMemory<char> text, TextShaperOptions options)
    {
        GlyphTypeface typeface = options.GlyphTypeface;
        double scale = options.FontRenderingEmSize / typeface.Metrics.DesignEmHeight;
        ReadOnlySpan<char> characters = text.Span;
        var glyphs = new List<GlyphInfo>(characters.Length);

        for (int index = 0; index < characters.Length;)
        {
            Codepoint codepoint = Codepoint.ReadAt(characters, index, out int count);
            if (codepoint.Value == '\r' && index + 1 < characters.Length && characters[index + 1] == '\n')
            {
                count = 2;
            }

            glyphs.Add(Shape(codepoint, index, typeface, scale, options));
            index += count;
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

    private sealed class ShaperTypeface : ITextShaperTypeface
    {
        public void Dispose()
        {
        }
    }
}
