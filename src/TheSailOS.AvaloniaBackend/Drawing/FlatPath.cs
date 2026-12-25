using Avalonia;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>A path made of straight lines only: what is left of a geometry once its curves are flattened.</summary>
internal sealed class FlatPath
{
    private readonly List<Point> _points = [];
    private readonly List<Contour> _contours = [];
    private int _start = -1;
    private bool _isFilled = true;

    public IReadOnlyList<Contour> Contours => _contours;

    public ReadOnlySpan<Point> PointsOf(Contour contour) =>
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_points).Slice(contour.Start, contour.Count);

    public void Begin(Point point, bool isFilled = true)
    {
        End(isClosed: false);
        _start = _points.Count;
        _isFilled = isFilled;
        _points.Add(point);
    }

    public void LineTo(Point point) => _points.Add(point);

    public void CubicTo(Point control1, Point control2, Point end)
    {
        Point start = _points[^1];

        // The second differences bound the distance between the curve and its chords (Wang's formula).
        double x = Math.Max(Math.Abs(start.X - (2 * control1.X) + control2.X), Math.Abs(control1.X - (2 * control2.X) + end.X));
        double y = Math.Max(Math.Abs(start.Y - (2 * control1.Y) + control2.Y), Math.Abs(control1.Y - (2 * control2.Y) + end.Y));
        const double Tolerance = 0.1;
        int steps = Math.Clamp((int)Math.Ceiling(Math.Sqrt(0.75 * Math.Sqrt((x * x) + (y * y)) / Tolerance)), 1, 64);

        for (int i = 1; i < steps; i++)
        {
            double t = (double)i / steps;
            double u = 1 - t;
            double a = u * u * u;
            double b = 3 * u * u * t;
            double c = 3 * u * t * t;
            double d = t * t * t;
            _points.Add(new Point(
                (a * start.X) + (b * control1.X) + (c * control2.X) + (d * end.X),
                (a * start.Y) + (b * control1.Y) + (c * control2.Y) + (d * end.Y)));
        }

        _points.Add(end);
    }

    public void End(bool isClosed)
    {
        if (_start < 0)
        {
            return;
        }

        _contours.Add(new Contour(_start, _points.Count - _start, isClosed, _isFilled));
        _start = -1;
    }

    /// <summary>Adds a closed polygon, always with the same orientation, so that overlapping ones merge.</summary>
    public void AddConvexPolygon(ReadOnlySpan<Point> corners)
    {
        double area = 0;
        for (int i = 0; i < corners.Length; i++)
        {
            Point next = corners[(i + 1) % corners.Length];
            area += (corners[i].X * next.Y) - (next.X * corners[i].Y);
        }

        Begin(corners[0]);
        for (int i = 1; i < corners.Length; i++)
        {
            LineTo(corners[area >= 0 ? i : corners.Length - i]);
        }

        End(isClosed: true);
    }

    /// <summary>How far to the left and right the lines reach between two heights.</summary>
    public (double Left, double Right)? GetExtent(double top, double bottom)
    {
        double left = double.MaxValue, right = double.MinValue;
        foreach (Contour contour in _contours)
        {
            ReadOnlySpan<Point> points = PointsOf(contour);
            Point previous = points[^1];
            foreach (Point point in points)
            {
                (Point upper, Point lower) = previous.Y < point.Y ? (previous, point) : (point, previous);
                if (upper.Y < bottom && lower.Y > top)
                {
                    foreach (double y in (ReadOnlySpan<double>)[Math.Max(upper.Y, top), Math.Min(lower.Y, bottom)])
                    {
                        double x = upper.X + ((lower.X - upper.X) * (y - upper.Y) / (lower.Y - upper.Y));
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                    }
                }

                previous = point;
            }
        }

        return left <= right ? (left, right) : null;
    }

    /// <summary>The area, negative if the contours turn the other way. Holes count against it.</summary>
    public double GetSignedArea()
    {
        double area = 0;
        foreach (Contour contour in _contours)
        {
            ReadOnlySpan<Point> points = PointsOf(contour);
            Point previous = points[^1];
            foreach (Point point in points)
            {
                area += ((previous.X * point.Y) - (point.X * previous.Y)) / 2;
                previous = point;
            }
        }

        return area;
    }

    public Rect GetBounds()
    {
        if (_points.Count == 0)
        {
            return default;
        }

        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (Point point in _points)
        {
            left = Math.Min(left, point.X);
            top = Math.Min(top, point.Y);
            right = Math.Max(right, point.X);
            bottom = Math.Max(bottom, point.Y);
        }

        return new Rect(left, top, right - left, bottom - top);
    }

    /// <summary>One figure of the path. Filling closes it whether <see cref="IsClosed"/> or not.</summary>
    internal readonly record struct Contour(int Start, int Count, bool IsClosed, bool IsFilled);
}
