using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Text;

internal sealed class GlyphRunImpl : IGlyphRunImpl
{
    private readonly PositionedGlyph[] _glyphs;

    public GlyphRunImpl(GlyphTypeface typeface, double emSize, IReadOnlyList<GlyphInfo> glyphs, Point baselineOrigin)
    {
        Typeface = typeface;
        FontRenderingEmSize = emSize;
        BaselineOrigin = baselineOrigin;

        _glyphs = new PositionedGlyph[glyphs.Count];
        double x = 0;
        for (int i = 0; i < _glyphs.Length; i++)
        {
            GlyphInfo glyph = glyphs[i];
            _glyphs[i] = new PositionedGlyph(
                glyph.GlyphIndex,
                new Point(baselineOrigin.X + x + glyph.GlyphOffset.X, baselineOrigin.Y + glyph.GlyphOffset.Y));
            x += glyph.GlyphAdvance;
        }

        // The line box plus a margin: slanted glyphs may lean out of it.
        double scale = emSize / typeface.Metrics.DesignEmHeight;
        double top = baselineOrigin.Y + (typeface.Metrics.Ascent * scale);
        double height = (typeface.Metrics.Descent - typeface.Metrics.Ascent) * scale;
        double margin = emSize / 8;
        Bounds = new Rect(baselineOrigin.X - margin, top - margin, x + (2 * margin), height + (2 * margin));
    }

    public GlyphTypeface Typeface { get; }

    public double FontRenderingEmSize { get; }

    public Point BaselineOrigin { get; }

    public Rect Bounds { get; }

    public ReadOnlySpan<PositionedGlyph> Glyphs => _glyphs;

    /// <summary>
    /// Where letters such as "g" cross a horizontal band, so that an underline can leave gaps. The band is
    /// measured from the baseline downwards; the result has a left and a right end for each glyph.
    /// </summary>
    public IReadOnlyList<float> GetIntersections(float lowerLimit, float upperLimit)
    {
        double scale = FontRenderingEmSize / Typeface.Metrics.DesignEmHeight;
        var result = new List<float>();
        foreach (PositionedGlyph glyph in _glyphs)
        {
            if (GlyphOutline.Get(Typeface, glyph.Index) is not { } outline || -outline.Bounds.Top * scale < lowerLimit)
            {
                // Most letters stand on the baseline and do not reach the band.
                continue;
            }

            FlatPath path = outline.Flatten(new Matrix(scale, 0, 0, -scale, glyph.Position.X, glyph.Position.Y - BaselineOrigin.Y));
            if (path.GetExtent(lowerLimit, upperLimit) is { } extent)
            {
                result.Add((float)extent.Left);
                result.Add((float)extent.Right);
            }
        }

        return result;
    }

    public GeometryImpl ToGeometry()
    {
        double scale = FontRenderingEmSize / Typeface.Metrics.DesignEmHeight;
        var outlines = new List<GeometryImpl>();
        foreach (PositionedGlyph glyph in _glyphs)
        {
            if (GlyphOutline.Get(Typeface, glyph.Index) is { } outline)
            {
                // Font units grow upwards.
                outlines.Add(new TransformedGeometry(outline, new Matrix(scale, 0, 0, -scale, glyph.Position.X, glyph.Position.Y)));
            }
        }

        return new GeometryGroupImpl(outlines, FillRule.NonZero);
    }

    public void Dispose()
    {
    }
}
