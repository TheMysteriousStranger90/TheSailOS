using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Base of all geometries: a shape that can flatten itself for any transform.</summary>
internal abstract class GeometryImpl : IGeometryImpl
{
    private FlatPath? _flat;
    private Rect? _bounds;

    public abstract FillRule FillRule { get; }

    public Rect Bounds => _bounds ??= Flat.GetBounds();

    public double ContourLength
    {
        get
        {
            double length = 0;
            foreach ((Point from, Point to) in Lines())
            {
                length += Point.Distance(from, to);
            }

            return length;
        }
    }

    /// <summary>The path in the geometry's own coordinates.</summary>
    protected FlatPath Flat => _flat ??= Flatten(Matrix.Identity);

    /// <summary>Appends the shape, transformed, to <paramref name="target"/>.</summary>
    public abstract void AppendTo(FlatPath target, Matrix transform);

    public FlatPath Flatten(Matrix transform)
    {
        var path = new FlatPath();
        AppendTo(path, transform);
        return path;
    }

    public Rect GetRenderBounds(IPen? pen) =>
        pen is null ? Bounds : Bounds.Inflate(pen.Thickness / 2 * (pen.LineJoin == PenLineJoin.Miter ? Math.Max(1, Math.Min(pen.MiterLimit, 4)) : 1));

    public IGeometryImpl GetWidenedGeometry(IPen pen) => new PolygonGeometry(Stroker.Stroke(Flat, pen), FillRule.NonZero);

    public bool FillContains(Point point)
    {
        int winding = 0;
        int crossings = 0;

        foreach (FlatPath.Contour contour in Flat.Contours)
        {
            if (!contour.IsFilled)
            {
                continue;
            }

            ReadOnlySpan<Point> points = Flat.PointsOf(contour);
            Point previous = points[^1];
            foreach (Point current in points)
            {
                bool crosses = previous.Y <= point.Y != current.Y <= point.Y;
                if (crosses && previous.X + ((point.Y - previous.Y) * (current.X - previous.X) / (current.Y - previous.Y)) > point.X)
                {
                    winding += current.Y > previous.Y ? 1 : -1;
                    crossings++;
                }

                previous = current;
            }
        }

        return FillRule == FillRule.NonZero ? winding != 0 : (crossings & 1) == 1;
    }

    public bool StrokeContains(IPen? pen, Point point) => pen is not null && GetWidenedGeometry(pen).FillContains(point);

    public static GeometryImpl Combine(GeometryImpl first, GeometryImpl second, GeometryCombineMode mode) =>
        new PolygonGeometry(PathCombiner.Combine(first.Flat, first.FillRule, second.Flat, second.FillRule, mode), FillRule.EvenOdd);

    public IntersectionResult GetFillIntersectionResult(IGeometryImpl geometry)
    {
        var other = (GeometryImpl)geometry;
        if (!Bounds.Intersects(other.Bounds) || IsEmpty(Combine(this, other, GeometryCombineMode.Intersect)))
        {
            return IntersectionResult.Empty;
        }

        return IsEmpty(Combine(other, this, GeometryCombineMode.Exclude)) ? IntersectionResult.FullyContains
            : IsEmpty(Combine(this, other, GeometryCombineMode.Exclude)) ? IntersectionResult.FullyInside
            : IntersectionResult.Intersects;

        static bool IsEmpty(GeometryImpl shape) => shape.Flat.Contours.Count == 0;
    }

    public IGeometryImpl? Intersect(IGeometryImpl geometry) => Combine(this, (GeometryImpl)geometry, GeometryCombineMode.Intersect);

    public ITransformedGeometryImpl WithTransform(Matrix transform) => new TransformedGeometry(this, transform);

    public bool TryGetPointAtDistance(double distance, out Point point) =>
        TryGetPointAndTangentAtDistance(distance, out point, out _);

    public bool TryGetPointAndTangentAtDistance(double distance, out Point point, out Point tangent)
    {
        double left = distance;
        foreach ((Point from, Point to) in Lines())
        {
            double length = Point.Distance(from, to);
            if (length > 0 && left <= length)
            {
                Vector direction = (to - from) / length;
                point = from + (direction * left);
                tangent = new Point(direction.X, direction.Y);
                return true;
            }

            left -= length;
        }

        point = default;
        tangent = default;
        return false;
    }

    public bool TryGetSegment(double startDistance, double stopDistance, bool startOnBeginFigure, [NotNullWhen(true)] out IGeometryImpl? segmentGeometry)
    {
        var path = new FlatPath();
        double position = 0;
        bool started = false;

        foreach ((Point from, Point to) in Lines())
        {
            double length = Point.Distance(from, to);
            double begin = Math.Max(startDistance, position) - position;
            double end = Math.Min(stopDistance, position + length) - position;
            if (length > 0 && end > begin)
            {
                Vector direction = (to - from) / length;
                if (!started)
                {
                    path.Begin(from + (direction * begin));
                    started = true;
                }

                path.LineTo(from + (direction * end));
            }

            position += length;
        }

        path.End(isClosed: false);
        segmentGeometry = started ? new PolygonGeometry(path, FillRule) : null;
        return started;
    }

    private IEnumerable<(Point From, Point To)> Lines()
    {
        foreach (FlatPath.Contour contour in Flat.Contours)
        {
            Point[] points = Flat.PointsOf(contour).ToArray();
            int lines = contour.IsClosed ? points.Length : points.Length - 1;
            for (int i = 0; i < lines; i++)
            {
                yield return (points[i], points[(i + 1) % points.Length]);
            }
        }
    }
}
