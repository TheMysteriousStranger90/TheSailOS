using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Text;

/// <summary>The shape of a letter in units of the font, slanted or made bolder if the font has no such style itself.</summary>
internal static class GlyphOutline
{
    private const double Slant = 0.2;
    private const double ExtraWeight = 1.0 / 24;

    /// <returns><see langword="null"/> for a glyph without a shape, such as a space.</returns>
    public static GeometryImpl? Get(GlyphTypeface typeface, ushort glyph)
    {
        if (typeface.GetGlyphOutline(glyph) is not GeometryImpl outline)
        {
            return null;
        }

        if (typeface.FontSimulations.HasFlag(FontSimulations.Bold))
        {
            var pen = new Pen(Brushes.Black, typeface.Metrics.DesignEmHeight * ExtraWeight, lineJoin: PenLineJoin.Round);
            outline = GeometryImpl.Combine(outline, (GeometryImpl)outline.GetWidenedGeometry(pen), GeometryCombineMode.Union);
        }

        return typeface.FontSimulations.HasFlag(FontSimulations.Oblique)
            ? new TransformedGeometry(outline, new Matrix(1, 0, Slant, 1, 0, 0))
            : outline;
    }
}
