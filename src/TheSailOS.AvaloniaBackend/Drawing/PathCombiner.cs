using Avalonia;
using Avalonia.Media;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>
/// Union, intersection, difference and exclusive-or of two shapes. The plane is cut into horizontal strips at
/// every corner and crossing; inside a strip no two edges cross, so it is made of plain trapezoids. Their
/// outer edges are then linked to contours again.
/// </summary>
internal static class PathCombiner
{
    /// <summary>Points closer than this are the same. Far below a pixel, far above the errors of the arithmetic.</summary>
    private const double Precision = 1.0 / 4096;

    /// <returns>Contours for <see cref="FillRule.EvenOdd"/>.</returns>
    public static FlatPath Combine(FlatPath first, FillRule firstRule, FlatPath second, FillRule secondRule, GeometryCombineMode mode)
    {
        var edges = new List<Edge>();
        Collect(first, 0, edges);
        Collect(second, 1, edges);

        double[] heights = GetHeights(edges);
        var sides = new List<(Point From, Point To)>();
        var floor = new List<(double Left, double Right)>();
        edges.Sort(static (a, b) => a.Top.CompareTo(b.Top));
        var active = new List<Edge>();
        int next = 0;

        for (int i = 0; i + 1 < heights.Length; i++)
        {
            double top = heights[i];
            double bottom = heights[i + 1];
            double middle = (top + bottom) / 2;
            while (next < edges.Count && edges[next].Top < middle)
            {
                active.Add(edges[next++]);
            }

            active.RemoveAll(edge => edge.Bottom < middle);
            active.Sort((a, b) => a.At(middle).CompareTo(b.At(middle)));

            var ceiling = new List<(double Left, double Right)>();
            var newFloor = new List<(double Left, double Right)>();
            foreach ((Edge left, Edge right) in GetSpans(active, firstRule, secondRule, mode))
            {
                var (topLeft, topRight) = (Snap(left.At(top)), Snap(right.At(top)));
                var (bottomLeft, bottomRight) = (Snap(left.At(bottom)), Snap(right.At(bottom)));
                sides.Add((new Point(topLeft, top), new Point(bottomLeft, bottom)));
                sides.Add((new Point(topRight, top), new Point(bottomRight, bottom)));
                ceiling.Add((topLeft, topRight));
                newFloor.Add((bottomLeft, bottomRight));
            }

            AddHorizontals(sides, floor, ceiling, top);
            floor = newFloor;
        }

        if (heights.Length > 0)
        {
            AddHorizontals(sides, floor, [], heights[^1]);
        }

        return Link(sides);
    }

    private static double Snap(double value) => Math.Round(value / Precision) * Precision;

    private static void Collect(FlatPath path, int shape, List<Edge> edges)
    {
        foreach (FlatPath.Contour contour in path.Contours)
        {
            if (!contour.IsFilled || contour.Count < 2)
            {
                continue;
            }

            ReadOnlySpan<Point> points = path.PointsOf(contour);
            Point previous = Round(points[^1]);
            foreach (Point point in points)
            {
                Point current = Round(point);
                if (previous.Y != current.Y)
                {
                    bool isDown = previous.Y < current.Y;
                    edges.Add(isDown ? new Edge(previous, current, shape, 1) : new Edge(current, previous, shape, -1));
                }

                previous = current;
            }
        }

        static Point Round(Point point) => new(Snap(point.X), Snap(point.Y));
    }

    private static double[] GetHeights(List<Edge> edges)
    {
        var heights = new SortedSet<double>();
        for (int i = 0; i < edges.Count; i++)
        {
            heights.Add(edges[i].Top);
            heights.Add(edges[i].Bottom);
            for (int j = 0; j < i; j++)
            {
                double top = Math.Max(edges[i].Top, edges[j].Top);
                double bottom = Math.Min(edges[i].Bottom, edges[j].Bottom);
                if (top >= bottom)
                {
                    continue;
                }

                double before = edges[i].At(top) - edges[j].At(top);
                double after = edges[i].At(bottom) - edges[j].At(bottom);
                if ((before < 0 && after > 0) || (before > 0 && after < 0))
                {
                    heights.Add(Snap(top + ((bottom - top) * before / (before - after))));
                }
            }
        }

        return [.. heights];
    }

    /// <summary>The pieces of a strip that belong to the result, each between two edges.</summary>
    private static IEnumerable<(Edge Left, Edge Right)> GetSpans(List<Edge> active, FillRule firstRule, FillRule secondRule, GeometryCombineMode mode)
    {
        int[] winding = [0, 0];
        int[] crossings = [0, 0];
        Edge? start = null;
        foreach (Edge edge in active)
        {
            winding[edge.Shape] += edge.Winding;
            crossings[edge.Shape]++;
            bool isInFirst = firstRule == FillRule.NonZero ? winding[0] != 0 : (crossings[0] & 1) == 1;
            bool isInSecond = secondRule == FillRule.NonZero ? winding[1] != 0 : (crossings[1] & 1) == 1;
            bool isInside = mode switch
            {
                GeometryCombineMode.Union => isInFirst || isInSecond,
                GeometryCombineMode.Intersect => isInFirst && isInSecond,
                GeometryCombineMode.Xor => isInFirst != isInSecond,
                _ => isInFirst && !isInSecond,
            };

            if (isInside && start is null)
            {
                start = edge;
            }
            else if (!isInside && start is { } left)
            {
                yield return (left, edge);
                start = null;
            }
        }
    }

    /// <summary>
    /// Between two strips there is an edge wherever only one of them belongs to the result. Counting the ends
    /// from left to right finds these places, also where rounding has put two ends in the wrong order.
    /// </summary>
    private static void AddHorizontals(
        List<(Point From, Point To)> sides, List<(double Left, double Right)> above, List<(double Left, double Right)> below, double y)
    {
        double[] ends = [.. above.Concat(below).SelectMany(span => new[] { span.Left, span.Right }).Order()];
        for (int i = 0; i + 1 < ends.Length; i += 2)
        {
            sides.Add((new Point(ends[i], y), new Point(ends[i + 1], y)));
        }
    }

    /// <summary>Follows the edges from end to end until each contour is closed.</summary>
    private static FlatPath Link(List<(Point From, Point To)> sides)
    {
        var atPoint = new Dictionary<Point, List<int>>();
        bool[] isUsed = new bool[sides.Count];
        for (int i = 0; i < sides.Count; i++)
        {
            if (sides[i].From == sides[i].To)
            {
                isUsed[i] = true;
                continue;
            }

            Add(sides[i].From, i);
            Add(sides[i].To, i);
        }

        var result = new FlatPath();
        for (int i = 0; i < sides.Count; i++)
        {
            if (isUsed[i])
            {
                continue;
            }

            isUsed[i] = true;
            var contour = new List<Point> { sides[i].From };
            Point end = sides[i].To;
            while (end != contour[0])
            {
                AddPoint(contour, end);
                int following = atPoint[end].FirstOrDefault(index => !isUsed[index], -1);
                if (following < 0)
                {
                    break;
                }

                isUsed[following] = true;
                end = sides[following].From == end ? sides[following].To : sides[following].From;
            }

            if (contour.Count > 2)
            {
                result.Begin(contour[0]);
                contour.Skip(1).ToList().ForEach(result.LineTo);
                result.End(isClosed: true);
            }
        }

        return result;

        void Add(Point point, int index)
        {
            if (!atPoint.TryGetValue(point, out List<int>? indices))
            {
                indices = [];
                atPoint.Add(point, indices);
            }

            indices.Add(index);
        }
    }

    /// <summary>Leaves out points in the middle of a straight line, which only the strips have made.</summary>
    private static void AddPoint(List<Point> contour, Point point)
    {
        if (contour.Count > 1)
        {
            Vector before = contour[^1] - contour[^2];
            Vector after = point - contour[^1];
            double cross = (before.X * after.Y) - (before.Y * after.X);
            if (Math.Abs(cross) <= 2 * Precision * (before.Length + after.Length) && Vector.Dot(before, after) > 0)
            {
                contour[^1] = point;
                return;
            }
        }

        contour.Add(point);
    }

    private readonly record struct Edge(Point Upper, Point Lower, int Shape, int Winding)
    {
        public double Top => Upper.Y;

        public double Bottom => Lower.Y;

        public double At(double y) =>
            y <= Top ? Upper.X : y >= Bottom ? Lower.X : Upper.X + ((Lower.X - Upper.X) * (y - Top) / (Bottom - Top));
    }
}
