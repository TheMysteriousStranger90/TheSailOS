using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Tests.Drawing;

public sealed class RasterizerTests
{
    private static readonly PixelRect s_canvas = new(0, 0, 20, 20);

    [Fact]
    public void Fill_PixelAlignedRectangle_CoversExactlyItsPixels()
    {
        CoverageMask mask = Rasterize(Rectangle(3, 4, 5, 6));

        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                bool inside = x is >= 3 and < 8 && y is >= 4 and < 10;
                Assert.Equal(inside ? 255 : 0, At(mask, x, y));
            }
        }
    }

    [Fact]
    public void Fill_HalfPixelOffset_CoversEdgePixelsByHalf()
    {
        CoverageMask mask = Rasterize(Rectangle(2.5, 2.5, 4, 4));

        Assert.InRange(At(mask, 2, 4), 126, 129);
        Assert.InRange(At(mask, 4, 2), 126, 129);
        Assert.InRange(At(mask, 2, 2), 62, 66);
        Assert.Equal(255, At(mask, 4, 4));
    }

    [Fact]
    public void Fill_ShapeLargerThanTheClip_CoversTheWholeClip()
    {
        CoverageMask mask = Rasterize(Rectangle(-100, -100, 400, 400));

        Assert.Equal(255, At(mask, 0, 0));
        Assert.Equal(255, At(mask, 19, 19));
    }

    [Fact]
    public void Fill_TwiceWithTheSameRasterizer_LeavesNothingBehind()
    {
        var rasterizer = new Rasterizer();
        CoverageMask.Create(rasterizer, Rectangle(-5, -5, 50, 50), FillRule.NonZero, s_canvas, 4);

        CoverageMask mask = CoverageMask.Create(rasterizer, Rectangle(1, 1, 1, 1), FillRule.NonZero, s_canvas, 4);

        Assert.Equal(255, TotalCoverage(mask));
    }

    [Theory]
    [InlineData(FillRule.EvenOdd, 0)]
    [InlineData(FillRule.NonZero, 255)]
    public void Fill_NestedContoursOfOneOrientation_FollowsTheFillRule(FillRule rule, int expectedInside)
    {
        var path = new FlatPath();
        AddRectangle(path, 0, 0, 10, 10);
        AddRectangle(path, 3, 3, 4, 4);

        CoverageMask mask = CoverageMask.Create(new Rasterizer(), path, rule, s_canvas, 4);

        Assert.Equal(expectedInside, At(mask, 5, 5));
        Assert.Equal(255, At(mask, 1, 1));
    }

    [Fact]
    public void Fill_Circle_HasTheAreaOfACircle()
    {
        const double Kappa = 0.5522847498;
        var path = new FlatPath();
        path.Begin(new Point(18, 10));
        path.CubicTo(new Point(18, 10 + (8 * Kappa)), new Point(10 + (8 * Kappa), 18), new Point(10, 18));
        path.CubicTo(new Point(10 - (8 * Kappa), 18), new Point(2, 10 + (8 * Kappa)), new Point(2, 10));
        path.CubicTo(new Point(2, 10 - (8 * Kappa)), new Point(10 - (8 * Kappa), 2), new Point(10, 2));
        path.CubicTo(new Point(10 + (8 * Kappa), 2), new Point(18, 10 - (8 * Kappa)), new Point(18, 10));
        path.End(isClosed: true);

        double area = TotalCoverage(Rasterize(path)) / 255.0;

        Assert.InRange(area, Math.PI * 64 * 0.98, Math.PI * 64 * 1.02);
    }

    [Fact]
    public void Stroke_ClosedSquareWithMiterJoins_CoversTheFrameButNotTheInside()
    {
        var path = new FlatPath();
        AddRectangle(path, 5, 5, 10, 10);
        var pen = new ImmutablePen(Brushes.Black, 2);

        CoverageMask mask = Rasterize(Stroker.Stroke(path, pen));

        Assert.Equal(255, At(mask, 4, 4));
        Assert.Equal(255, At(mask, 15, 15));
        Assert.Equal(255, At(mask, 10, 5));
        Assert.Equal(0, At(mask, 10, 10));
        Assert.Equal(0, At(mask, 3, 10));
    }

    [Fact]
    public void Stroke_DashedLine_LeavesGaps()
    {
        var path = new FlatPath();
        path.Begin(new Point(0, 10));
        path.LineTo(new Point(20, 10));
        path.End(isClosed: false);
        var pen = new ImmutablePen(Brushes.Black, 2, new ImmutableDashStyle([2, 2], 0));

        CoverageMask mask = Rasterize(Stroker.Stroke(path, pen));

        Assert.Equal(255, At(mask, 1, 10));
        Assert.Equal(0, At(mask, 5, 10));
        Assert.Equal(255, At(mask, 9, 10));
    }

    private static CoverageMask Rasterize(FlatPath path) =>
        CoverageMask.Create(new Rasterizer(), path, FillRule.NonZero, s_canvas, 4);

    private static FlatPath Rectangle(double x, double y, double width, double height)
    {
        var path = new FlatPath();
        AddRectangle(path, x, y, width, height);
        return path;
    }

    private static void AddRectangle(FlatPath path, double x, double y, double width, double height)
    {
        path.Begin(new Point(x, y));
        path.LineTo(new Point(x + width, y));
        path.LineTo(new Point(x + width, y + height));
        path.LineTo(new Point(x, y + height));
        path.End(isClosed: true);
    }

    private static int At(CoverageMask mask, int x, int y) => mask.Row(x, y, 1)[0];

    private static int TotalCoverage(CoverageMask mask)
    {
        int total = 0;
        for (int y = 0; y < 20; y++)
        {
            foreach (byte value in mask.Row(0, y, 20))
            {
                total += value;
            }
        }

        return total;
    }
}
