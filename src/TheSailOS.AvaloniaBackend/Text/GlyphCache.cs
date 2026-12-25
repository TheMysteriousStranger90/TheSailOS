using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Text;

/// <summary>
/// Keeps the coverage of glyphs already drawn. Text is drawn on one thread, so there is no locking.
/// </summary>
internal static class GlyphCache
{
    /// <summary>Glyphs are placed at quarters of a pixel: finer steps are not visible.</summary>
    private const int PositionsPerPixel = 4;
    private const int LinesPerPixel = 8;
    private const int MaxGlyphs = 4096;

    private static readonly Dictionary<Key, CoverageMask?> s_masks = [];
    private static readonly Rasterizer s_rasterizer = new();

    /// <param name="x">The horizontal device position of the glyph origin.</param>
    /// <param name="left">The pixel column the bounds of the mask are relative to.</param>
    /// <returns><see langword="null"/> for a glyph without an outline, such as a space.</returns>
    public static CoverageMask? Get(GlyphTypeface typeface, ushort glyph, double size, double x, out int left)
    {
        int position = (int)Math.Round(x * PositionsPerPixel);
        left = (int)Math.Floor((double)position / PositionsPerPixel);
        int fraction = position - (left * PositionsPerPixel);

        var key = new Key(typeface, glyph, (int)Math.Round(size * 64), fraction);
        if (!s_masks.TryGetValue(key, out CoverageMask? mask))
        {
            if (s_masks.Count >= MaxGlyphs)
            {
                s_masks.Clear();
            }

            mask = Create(typeface, glyph, size, (double)fraction / PositionsPerPixel);
            s_masks.Add(key, mask);
        }

        return mask;
    }

    private static CoverageMask? Create(GlyphTypeface typeface, ushort glyph, double size, double offset)
    {
        if (typeface.GetGlyphOutline(glyph) is not GeometryImpl outline)
        {
            return null;
        }

        double scale = size / typeface.Metrics.DesignEmHeight;
        FlatPath path = outline.Flatten(new Matrix(scale, 0, 0, -scale, offset, 0));
        Rect ink = path.GetBounds();
        int leftEdge = (int)Math.Floor(ink.X);
        int topEdge = (int)Math.Floor(ink.Y);
        var bounds = new PixelRect(
            leftEdge, topEdge, (int)Math.Ceiling(ink.Right) - leftEdge, (int)Math.Ceiling(ink.Bottom) - topEdge);
        return bounds.Width <= 0 || bounds.Height <= 0
            ? null
            : CoverageMask.Create(s_rasterizer, path, FillRule.NonZero, bounds, LinesPerPixel);
    }

    private readonly record struct Key(GlyphTypeface Typeface, ushort Glyph, int Size, int Fraction);
}
