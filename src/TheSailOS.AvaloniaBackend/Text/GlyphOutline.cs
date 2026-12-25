using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Text;

/// <summary>The shape of a letter in units of the font, slanted or made bolder if the font has no such style itself.</summary>
internal static class GlyphOutline
{
    private const double Slant = 0.2;
    private const double ExtraWeight = 1.0 / 24;

    /// <summary>Bold letters are put together at this size; fine enough for headlines and with few corners.</summary>
    private const double BoldSize = 256;
    private const int MaximumCached = 512;

    private static readonly Dictionary<(GlyphTypeface Typeface, ushort Glyph), GeometryImpl> s_bold = [];

    /// <returns><see langword="null"/> for a glyph without a shape, such as a space.</returns>
    public static GeometryImpl? Get(GlyphTypeface typeface, ushort glyph)
    {
        if (typeface.GetGlyphOutline(glyph) is not GeometryImpl outline)
        {
            return null;
        }

        if (typeface.FontSimulations.HasFlag(FontSimulations.Bold))
        {
            outline = GetBold(typeface, glyph, outline);
        }

        return typeface.FontSimulations.HasFlag(FontSimulations.Oblique)
            ? new TransformedGeometry(outline, new Matrix(1, 0, Slant, 1, 0, 0))
            : outline;
    }

    private static GeometryImpl GetBold(GlyphTypeface typeface, ushort glyph, GeometryImpl outline)
    {
        if (!s_bold.TryGetValue((typeface, glyph), out GeometryImpl? bold))
        {
            if (s_bold.Count == MaximumCached)
            {
                s_bold.Clear();
            }

            double scale = BoldSize / typeface.Metrics.DesignEmHeight;
            bold = new TransformedGeometry(MakeBold(outline.Flatten(Matrix.CreateScale(scale, scale))), Matrix.CreateScale(1 / scale, 1 / scale));
            s_bold.Add((typeface, glyph), bold);
        }

        return bold;
    }

    /// <summary>
    /// Lays a line over the edge. The pieces of a line all turn the same way, so when the letter turns that way
    /// too, the rule for non-zero winding merges them without any search for crossings.
    /// </summary>
    internal static GeometryImpl MakeBold(FlatPath letter)
    {
        FlatPath result = Stroker.Stroke(letter, new ImmutablePen(Brushes.Black, BoldSize * ExtraWeight));
        bool isReversed = letter.GetSignedArea() * result.GetSignedArea() < 0;
        foreach (FlatPath.Contour contour in letter.Contours)
        {
            Point[] points = letter.PointsOf(contour).ToArray();
            if (isReversed)
            {
                Array.Reverse(points);
            }

            result.Begin(points[0]);
            foreach (Point point in points.AsSpan(1))
            {
                result.LineTo(point);
            }

            result.End(isClosed: true);
        }

        return new PolygonGeometry(result, FillRule.NonZero);
    }
}
