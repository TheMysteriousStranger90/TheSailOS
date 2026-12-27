using Avalonia;
using Avalonia.Media;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>
/// Builds the outline of a stroked path as a set of overlapping convex pieces: one quad per line, plus
/// joins and caps. Filled with <see cref="FillRule.NonZero"/> they merge into the stroke.
/// </summary>
internal static class Stroker
{
    public static FlatPath Stroke(FlatPath path, IPen pen)
    {
        var result = new FlatPath();
        double radius = pen.Thickness / 2;
        if (radius <= 0)
        {
            return result;
        }

        FlatPath source = pen.DashStyle?.Dashes is { Count: > 0 } dashes
            ? Dash(path, dashes, pen.DashStyle.Offset, pen.Thickness)
            : path;

        foreach (FlatPath.Contour contour in source.Contours)
        {
            StrokeContour(result, source.PointsOf(contour), contour.IsClosed, pen, radius);
        }

        return result;
    }

    private static void StrokeContour(FlatPath result, ReadOnlySpan<Point> all, bool isClosed, IPen pen, double radius)
    {
        List<Point> points = WithoutRepeats(all, isClosed);
        if (points.Count < 2)
        {
            return;
        }

        int lines = isClosed ? points.Count : points.Count - 1;
        for (int i = 0; i < lines; i++)
        {
            Point from = points[i];
            Point to = points[(i + 1) % points.Count];
            Vector along = Direction(from, to) * radius;
            Vector side = new(-along.Y, along.X);

            if (!isClosed && pen.LineCap == PenLineCap.Square)
            {
                from -= i == 0 ? along : default;
                to += i == lines - 1 ? along : default;
            }

            result.AddConvexPolygon([from + side, to + side, to - side, from - side]);

            if (isClosed || i < lines - 1)
            {
                AddJoin(result, from, to, points[(i + 2) % points.Count], pen, radius);
            }
        }

        if (!isClosed && pen.LineCap == PenLineCap.Round)
        {
            AddCircle(result, points[0], radius);
            AddCircle(result, points[^1], radius);
        }
    }

    private static void AddJoin(FlatPath result, Point previous, Point corner, Point next, IPen pen, double radius)
    {
        Vector incoming = Direction(previous, corner);
        Vector outgoing = Direction(corner, next);
        double cross = (incoming.X * outgoing.Y) - (incoming.Y * outgoing.X);
        double dot = (incoming.X * outgoing.X) + (incoming.Y * outgoing.Y);

        if (dot > 0.999)
        {
            return;
        }

        if (pen.LineJoin == PenLineJoin.Round)
        {
            AddCircle(result, corner, radius);
            return;
        }

        // The gap opens on the outer side of the turn.
        double outer = cross >= 0 ? -radius : radius;
        Point first = corner + (new Vector(-incoming.Y, incoming.X) * outer);
        Point second = corner + (new Vector(-outgoing.Y, outgoing.X) * outer);

        // The miter is 1 / cos(half the turn) times the radius long.
        double halfTurnCosine = Math.Sqrt(Math.Max(0, (1 + dot) / 2));
        if (pen.LineJoin == PenLineJoin.Miter && halfTurnCosine > 1e-3 && 1 / halfTurnCosine <= pen.MiterLimit)
        {
            Vector middle = (first - corner) + (second - corner);
            Point tip = corner + (middle / middle.Length * (radius / halfTurnCosine));
            result.AddConvexPolygon([corner, first, tip, second]);
        }
        else
        {
            result.AddConvexPolygon([corner, first, second]);
        }
    }

    private static void AddCircle(FlatPath result, Point center, double radius)
    {
        int corners = Math.Clamp((int)(radius * 4), 8, 64);
        Span<Point> points = stackalloc Point[corners];
        for (int i = 0; i < corners; i++)
        {
            (double sin, double cos) = Math.SinCos(Math.Tau * i / corners);
            points[i] = new Point(center.X + (radius * cos), center.Y + (radius * sin));
        }

        result.AddConvexPolygon(points);
    }

    private static FlatPath Dash(FlatPath path, IReadOnlyList<double> dashes, double offset, double thickness)
    {
        var result = new FlatPath();
        double total = dashes.Sum() * thickness;
        if (total <= 0)
        {
            return path;
        }

        foreach (FlatPath.Contour contour in path.Contours)
        {
            ReadOnlySpan<Point> points = path.PointsOf(contour);
            int index = 0;
            double remaining = ((offset * thickness) % total + total) % total;
            while (remaining >= dashes[index % dashes.Count] * thickness)
            {
                remaining -= dashes[index % dashes.Count] * thickness;
                index++;
            }

            double left = (dashes[index % dashes.Count] * thickness) - remaining;
            bool isDrawn = index % 2 == 0;
            if (isDrawn)
            {
                result.Begin(points[0]);
            }

            int lines = contour.IsClosed ? points.Length : points.Length - 1;
            for (int i = 0; i < lines; i++)
            {
                Point from = points[i];
                Point to = points[(i + 1) % points.Length];
                double length = Point.Distance(from, to);
                double position = 0;

                while (length - position > left)
                {
                    position += left;
                    Point split = from + ((to - from) * (position / length));
                    if (isDrawn)
                    {
                        result.LineTo(split);
                        result.End(isClosed: false);
                    }
                    else
                    {
                        result.Begin(split);
                    }

                    isDrawn = !isDrawn;
                    index++;
                    left = Math.Max(1e-3, dashes[index % dashes.Count] * thickness);
                }

                left -= length - position;
                if (isDrawn)
                {
                    result.LineTo(to);
                }
            }

            result.End(isClosed: false);
        }

        return result;
    }

    private static List<Point> WithoutRepeats(ReadOnlySpan<Point> points, bool isClosed)
    {
        var result = new List<Point>(points.Length);
        foreach (Point point in points)
        {
            if (result.Count == 0 || Point.Distance(result[^1], point) > 1e-6)
            {
                result.Add(point);
            }
        }

        if (isClosed && result.Count > 1 && Point.Distance(result[^1], result[0]) <= 1e-6)
        {
            result.RemoveAt(result.Count - 1);
        }

        return result;
    }

    private static Vector Direction(Point from, Point to)
    {
        Vector difference = to - from;
        return difference / difference.Length;
    }
}
