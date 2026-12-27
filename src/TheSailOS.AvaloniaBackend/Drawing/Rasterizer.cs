using Avalonia;
using Avalonia.Media;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>
/// Turns a path into anti-aliased coverage, one pixel row at a time. Each row is sampled on several
/// horizontal lines; along each line the covered width of a pixel is exact. Rows with only vertical edges
/// need a single line, rows where something begins, ends or runs almost flat need many.
/// </summary>
internal sealed class Rasterizer
{
    private const int LinesForSteepEdges = 4;
    private const int LinesForDetails = 16;

    /// <summary>An edge that moves by more columns than this within one row counts as flat.</summary>
    private const double FlatSlope = 1.5;

    private readonly List<Edge> _edges = [];
    private readonly List<int> _active = [];
    private readonly List<Crossing> _crossings = [];
    private float[] _partial = [];
    private float[] _delta = [];
    private byte[] _coverage = [];

    public void Fill<TSink>(FlatPath path, FillRule fillRule, PixelRect clip, ref TSink sink)
        where TSink : struct, ICoverageSink
    {
        if (clip.Width <= 0 || clip.Height <= 0 || !CollectEdges(path, clip, out int top, out int bottom))
        {
            return;
        }

        EnsureWidth(clip.Width);
        _edges.Sort(static (a, b) => a.Top.CompareTo(b.Top));
        _active.Clear();

        int nextEdge = 0;
        for (int y = top; y < bottom; y++)
        {
            int minX = int.MaxValue;
            int maxX = -1;
            int linesPerPixel = CountLines(y, nextEdge);
            float weight = 255f / linesPerPixel;

            for (int line = 0; line < linesPerPixel; line++)
            {
                double sampleY = y + ((line + 0.5) / linesPerPixel);

                while (nextEdge < _edges.Count && _edges[nextEdge].Top <= sampleY)
                {
                    _active.Add(nextEdge++);
                }

                CollectCrossings(sampleY);
                AddSpans(fillRule, clip, weight, ref minX, ref maxX);
            }

            if (maxX >= minX)
            {
                EmitRow(y, clip.X, minX, maxX, ref sink);
            }
        }
    }

    private int CountLines(int y, int nextEdge)
    {
        int lines = 1;
        for (int i = nextEdge; i < _edges.Count && _edges[i].Top < y + 1; i++)
        {
            lines = Math.Max(lines, _edges[i].Top > y ? LinesForDetails : CountLines(y, _edges[i]));
        }

        foreach (int index in _active)
        {
            // Edges that ended before are removed only when the next line is sampled.
            if (_edges[index].Bottom > y)
            {
                lines = Math.Max(lines, CountLines(y, _edges[index]));
            }
        }

        return lines;

        static int CountLines(int y, Edge edge) =>
            edge.Bottom < y + 1 || Math.Abs(edge.Slope) > FlatSlope ? LinesForDetails
            : edge.Slope == 0 ? 1
            : LinesForSteepEdges;
    }

    private bool CollectEdges(FlatPath path, PixelRect clip, out int top, out int bottom)
    {
        _edges.Clear();
        double minY = double.MaxValue;
        double maxY = double.MinValue;

        foreach (FlatPath.Contour contour in path.Contours)
        {
            if (!contour.IsFilled || contour.Count < 2)
            {
                continue;
            }

            ReadOnlySpan<Point> points = path.PointsOf(contour);
            Point previous = points[^1];
            foreach (Point point in points)
            {
                if (previous.Y != point.Y && double.IsFinite(previous.X + previous.Y + point.X + point.Y))
                {
                    bool down = previous.Y < point.Y;
                    (Point upper, Point lower) = down ? (previous, point) : (point, previous);

                    if (lower.Y > clip.Y && upper.Y < clip.Bottom)
                    {
                        double slope = (lower.X - upper.X) / (lower.Y - upper.Y);
                        _edges.Add(new Edge(upper.Y, lower.Y, upper.X, slope, down ? 1 : -1));
                        minY = Math.Min(minY, upper.Y);
                        maxY = Math.Max(maxY, lower.Y);
                    }
                }

                previous = point;
            }
        }

        top = Math.Max(clip.Y, (int)Math.Floor(Math.Max(minY, clip.Y)));
        bottom = Math.Min(clip.Bottom, (int)Math.Ceiling(Math.Min(maxY, clip.Bottom)));
        return _edges.Count > 0 && bottom > top;
    }

    private void CollectCrossings(double sampleY)
    {
        _crossings.Clear();

        for (int i = _active.Count - 1; i >= 0; i--)
        {
            Edge edge = _edges[_active[i]];
            if (edge.Bottom <= sampleY)
            {
                _active[i] = _active[^1];
                _active.RemoveAt(_active.Count - 1);
                continue;
            }

            var crossing = new Crossing(edge.X + ((sampleY - edge.Top) * edge.Slope), edge.Winding);

            // Insertion sort: there are few crossings and they are nearly sorted from the line before.
            int position = _crossings.Count;
            _crossings.Add(crossing);
            while (position > 0 && _crossings[position - 1].X > crossing.X)
            {
                _crossings[position] = _crossings[position - 1];
                position--;
            }

            _crossings[position] = crossing;
        }
    }

    private void AddSpans(FillRule fillRule, PixelRect clip, float weight, ref int minX, ref int maxX)
    {
        int winding = 0;

        for (int i = 0; i + 1 < _crossings.Count; i++)
        {
            winding += _crossings[i].Winding;
            bool inside = fillRule == FillRule.NonZero ? winding != 0 : (i & 1) == 0;
            if (!inside)
            {
                continue;
            }

            float from = (float)Math.Clamp(_crossings[i].X - clip.X, 0, clip.Width);
            float to = (float)Math.Clamp(_crossings[i + 1].X - clip.X, 0, clip.Width);
            if (to <= from)
            {
                continue;
            }

            int first = (int)from;
            int last = (int)to;
            if (first == last)
            {
                _partial[first] += (to - from) * weight;
            }
            else
            {
                _partial[first] += (first + 1 - from) * weight;
                _partial[last] += (to - last) * weight;
                _delta[first + 1] += weight;
                _delta[last] -= weight;
            }

            minX = Math.Min(minX, first);
            maxX = Math.Max(maxX, Math.Min(last, clip.Width - 1));
        }
    }

    private void EmitRow<TSink>(int y, int clipLeft, int minX, int maxX, ref TSink sink)
        where TSink : struct, ICoverageSink
    {
        float running = 0;
        for (int x = minX; x <= maxX; x++)
        {
            running += _delta[x];
            _coverage[x] = (byte)Math.Clamp((int)(running + _partial[x] + 0.5f), 0, 255);
        }

        // One past maxX: a span that ends exactly on the clip edge leaves its closing delta there.
        Array.Clear(_partial, minX, maxX - minX + 2);
        Array.Clear(_delta, minX, maxX - minX + 2);

        sink.Row(y, clipLeft + minX, _coverage.AsSpan(minX, maxX - minX + 1));
    }

    private void EnsureWidth(int width)
    {
        if (_coverage.Length >= width + 2)
        {
            return;
        }

        _partial = new float[width + 2];
        _delta = new float[width + 2];
        _coverage = new byte[width + 2];
    }

    private readonly record struct Edge(double Top, double Bottom, double X, double Slope, int Winding);

    private readonly record struct Crossing(double X, int Winding);
}
