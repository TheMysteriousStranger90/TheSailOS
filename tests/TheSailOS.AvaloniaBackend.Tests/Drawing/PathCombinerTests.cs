using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Tests.Drawing;

public sealed class PathCombinerTests
{
    private const int Size = 100;

    [Theory]
    [InlineData(GeometryCombineMode.Union, 700)]
    [InlineData(GeometryCombineMode.Intersect, 100)]
    [InlineData(GeometryCombineMode.Exclude, 300)]
    [InlineData(GeometryCombineMode.Xor, 600)]
    public void Combine_OverlappingSquares_HasTheExactAreaAndOneOutline(GeometryCombineMode mode, double expectedArea)
    {
        GeometryImpl first = PathGeometryImpl.FromRectangle(new RoundedRect(new Rect(10, 10, 20, 20)));
        GeometryImpl second = PathGeometryImpl.FromRectangle(new RoundedRect(new Rect(20, 20, 20, 20)));

        FlatPath result = PathCombiner.Combine(first.Flatten(Matrix.Identity), FillRule.NonZero, second.Flatten(Matrix.Identity), FillRule.NonZero, mode);

        Assert.Equal(expectedArea, GetArea(result), 0.5);
        Assert.Equal(mode == GeometryCombineMode.Xor ? 2 : 1, result.Contours.Count);
    }

    [Theory]
    [InlineData(GeometryCombineMode.Union)]
    [InlineData(GeometryCombineMode.Intersect)]
    [InlineData(GeometryCombineMode.Exclude)]
    [InlineData(GeometryCombineMode.Xor)]
    public void Combine_Circles_CoversThePixelsThatTheModeSays(GeometryCombineMode mode)
    {
        GeometryImpl first = PathGeometryImpl.FromEllipse(new Rect(5.3, 8.1, 60, 70));
        GeometryImpl second = PathGeometryImpl.FromEllipse(new Rect(31.7, 2.9, 64, 58));

        FlatPath result = PathCombiner.Combine(first.Flatten(Matrix.Identity), first.FillRule, second.Flatten(Matrix.Identity), second.FillRule, mode);

        Assert.Equal(mode == GeometryCombineMode.Xor ? 2 : 1, result.Contours.Count);
        CoverageMask mask = Rasterize(result);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                // Pixels on an edge belong to both sides.
                if (Contains(first, x, y) is { } inFirst && Contains(second, x, y) is { } inSecond)
                {
                    bool expected = mode switch
                    {
                        GeometryCombineMode.Union => inFirst || inSecond,
                        GeometryCombineMode.Intersect => inFirst && inSecond,
                        GeometryCombineMode.Exclude => inFirst && !inSecond,
                        _ => inFirst != inSecond,
                    };
                    Assert.Equal(expected ? 255 : 0, mask.Row(x, y, 1)[0]);
                }
            }
        }
    }

    [Fact]
    public void Combine_ShapeWithinAnother_LeavesAHole()
    {
        GeometryImpl outer = PathGeometryImpl.FromRectangle(new RoundedRect(new Rect(10, 10, 40, 40)));
        GeometryImpl inner = PathGeometryImpl.FromRectangle(new RoundedRect(new Rect(20, 20, 10, 10)));

        FlatPath result = PathCombiner.Combine(outer.Flatten(Matrix.Identity), FillRule.NonZero, inner.Flatten(Matrix.Identity), FillRule.NonZero, GeometryCombineMode.Exclude);

        Assert.Equal(2, result.Contours.Count);
        Assert.Equal(1500, GetArea(result), 0.5);
    }

    [Fact]
    public void Combine_ShapesApart_IntersectToNothing()
    {
        GeometryImpl first = PathGeometryImpl.FromEllipse(new Rect(0, 0, 20, 20));
        GeometryImpl second = PathGeometryImpl.FromEllipse(new Rect(50, 50, 20, 20));

        FlatPath result = PathCombiner.Combine(first.Flatten(Matrix.Identity), FillRule.NonZero, second.Flatten(Matrix.Identity), FillRule.NonZero, GeometryCombineMode.Intersect);

        Assert.Empty(result.Contours);
    }

    private static bool? Contains(GeometryImpl shape, int x, int y)
    {
        bool[] corners = [.. new[] { (0, 0), (1, 0), (0, 1), (1, 1) }.Select(corner => shape.FillContains(new Point(x + corner.Item1, y + corner.Item2)))];
        return corners.Distinct().Count() == 1 ? corners[0] : null;
    }

    private static CoverageMask Rasterize(FlatPath path) =>
        CoverageMask.Create(new Rasterizer(), path, FillRule.EvenOdd, new PixelRect(0, 0, Size, Size));

    private static double GetArea(FlatPath path)
    {
        CoverageMask mask = Rasterize(path);
        return Enumerable.Range(0, Size).Sum(y => mask.Row(0, y, Size).ToArray().Sum(value => value)) / 255.0;
    }
}
