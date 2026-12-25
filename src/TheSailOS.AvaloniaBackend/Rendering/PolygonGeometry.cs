using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>A geometry that is already flat, such as the outline of a stroke.</summary>
internal sealed class PolygonGeometry(FlatPath path, FillRule fillRule) : GeometryImpl
{
    public override FillRule FillRule => fillRule;

    public override void AppendTo(FlatPath target, Matrix transform)
    {
        foreach (FlatPath.Contour contour in path.Contours)
        {
            ReadOnlySpan<Point> points = path.PointsOf(contour);
            target.Begin(points[0].Transform(transform), contour.IsFilled);
            foreach (Point point in points[1..])
            {
                target.LineTo(point.Transform(transform));
            }

            target.End(contour.IsClosed);
        }
    }
}
