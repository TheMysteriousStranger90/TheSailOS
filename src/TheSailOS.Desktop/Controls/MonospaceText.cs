using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace TheSailOS.Desktop.Controls;

/// <summary>
/// Draws text in which every character has the same width: JetBrains Mono, under the SIL Open Font License, see
/// <c>Assets/Fonts/JetBrainsMono-OFL.txt</c>. It leaves out the layout of Avalonia, which such text does not need.
/// </summary>
internal static class MonospaceText
{
    private const double Size = 15;

    private static readonly GlyphTypeface s_typeface = new Typeface("fonts:Sail#JetBrains Mono").GlyphTypeface;
    private static readonly ushort s_unknown = Find('?');

    /// <summary>The width of a character.</summary>
    public static double CellWidth { get; } = GetAdvance();

    /// <summary>The height of a line.</summary>
    public const double CellHeight = 20;

    private static readonly double s_baseline = GetBaseline();

    /// <param name="context">Where to draw.</param>
    /// <param name="brush">The colour.</param>
    /// <param name="text">The characters. A tab counts as one space.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top of the line.</param>
    public static void Draw(DrawingContext context, IBrush brush, string text, double x, double y)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var glyphs = new GlyphInfo[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            glyphs[i] = new GlyphInfo(text[i] == '\t' ? Find(' ') : Find(text[i]) is > 0 and ushort glyph ? glyph : s_unknown, i, CellWidth);
        }

        using var run = new GlyphRun(s_typeface, Size, text.AsMemory(), glyphs, new Point(x, y + s_baseline));
        context.DrawGlyphRun(brush, run);
    }

    private static ushort Find(char character) => s_typeface.CharacterToGlyphMap.TryGetGlyph(character, out ushort glyph) ? glyph : (ushort)0;

    private static double GetAdvance() =>
        s_typeface.TryGetHorizontalGlyphAdvance(Find('0'), out ushort advance) ? advance * Size / s_typeface.Metrics.DesignEmHeight : Size * 0.6;

    private static double GetBaseline()
    {
        double scale = Size / s_typeface.Metrics.DesignEmHeight;
        double ascent = -s_typeface.Metrics.Ascent * scale;
        double descent = s_typeface.Metrics.Descent * scale;
        return Math.Round(((CellHeight - ascent - descent) / 2) + ascent);
    }
}
