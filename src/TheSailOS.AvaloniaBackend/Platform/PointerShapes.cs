using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>Draws the standard mouse pointers: white with a dark outline, visible on any background and sharp at any scale.</summary>
internal static class PointerShapes
{
    /// <summary>All shapes are designed in a square of this size, their hot spot at a given place.</summary>
    private const double DesignSize = 26;
    private const double Outline = 1;

    private static readonly Dictionary<(StandardCursorType Type, double Scale), PointerShape> s_cache = [];

    public static PointerShape Get(ICursorImpl? cursor, double scale)
    {
        if (cursor is CursorImpl { Image: { } image } own)
        {
            return new PointerShape(image, own.HotSpot.X, own.HotSpot.Y);
        }

        StandardCursorType type = (cursor as CursorImpl)?.Type ?? StandardCursorType.Arrow;
        if (!s_cache.TryGetValue((type, scale), out PointerShape? shape))
        {
            shape = Draw(type, scale);
            s_cache.Add((type, scale), shape);
        }

        return shape;
    }

    private static PointerShape Draw(StandardCursorType type, double scale)
    {
        (GeometryImpl? geometry, Point hotSpot) = Create(type);
        if (geometry is null)
        {
            return new PointerShape(new PixelBuffer(0, 0), 0, 0);
        }

        int size = (int)Math.Ceiling(DesignSize * scale);
        var image = new PixelBuffer(size, size);
        using var context = new DrawingContextImpl(image)
        {
            Transform = Matrix.CreateTranslation(Outline, Outline) * Matrix.CreateScale(scale, scale),
        };
        context.DrawGeometry(null, new Pen(Brushes.Black, 2 * Outline, lineJoin: PenLineJoin.Round), geometry);
        context.DrawGeometry(Brushes.White, null, geometry);
        return new PointerShape(image, (int)((hotSpot.X + Outline) * scale), (int)((hotSpot.Y + Outline) * scale));
    }

    private static (GeometryImpl? Shape, Point HotSpot) Create(StandardCursorType type)
    {
        var center = new Point(12, 12);
        return type switch
        {
            StandardCursorType.None => (null, default),
            StandardCursorType.Ibeam => (Union(Box(11, 3, 2, 18), Box(8, 2, 8, 2), Box(8, 20, 8, 2)), center),
            StandardCursorType.Cross => (Union(Box(11, 2, 2, 20), Box(2, 11, 20, 2)), center),
            StandardCursorType.Hand => (CreateHand(), new Point(8, 0)),
            StandardCursorType.Wait => (CreateHourglass(0, 1), center),
            StandardCursorType.AppStarting => (Union(CreateArrow(), CreateHourglass(12, 0.55)), default),
            StandardCursorType.Help => (Union(CreateArrow(), CreateQuestionMark()), default),
            StandardCursorType.UpArrow => (Union(Polygon((12, 1), (18, 8), (6, 8)), Box(10.5, 7, 3, 15)), new Point(12, 1)),
            StandardCursorType.No => (CreateNo(), center),
            StandardCursorType.SizeAll => (Union(CreateDoubleArrow(0), CreateDoubleArrow(90)), center),
            StandardCursorType.SizeWestEast or StandardCursorType.LeftSide or StandardCursorType.RightSide => (CreateDoubleArrow(0), center),
            StandardCursorType.SizeNorthSouth or StandardCursorType.TopSide or StandardCursorType.BottomSide => (CreateDoubleArrow(90), center),
            StandardCursorType.TopLeftCorner or StandardCursorType.BottomRightCorner => (CreateDoubleArrow(45), center),
            StandardCursorType.TopRightCorner or StandardCursorType.BottomLeftCorner => (CreateDoubleArrow(-45), center),
            _ => (CreateArrow(), default),
        };
    }

    private static PathGeometryImpl CreateArrow() =>
        Polygon((0, 0), (0, 16), (3.8, 12.6), (6.3, 18.4), (8.9, 17.3), (6.4, 11.6), (11.4, 11.2));

    /// <summary>A pointing hand: one long finger, three short ones, a thumb and the palm.</summary>
    private static GeometryImpl CreateHand() => Union(
        Box(6.5, 0, 3.2, 14, 1.6),
        Box(9.5, 7, 3.2, 8, 1.6),
        Box(12.5, 7.8, 3.2, 8, 1.6),
        Box(15.5, 8.8, 3, 8, 1.5),
        Polygon((6.5, 12), (3.2, 9.6), (1.4, 11), (6, 17), (6.8, 14)),
        Box(5.4, 11.6, 13.1, 9.4, 3));

    private static TransformedGeometry CreateHourglass(double offset, double scale)
    {
        GeometryImpl shape = Union(
            Box(5, 1, 14, 2.4), Box(5, 20.6, 14, 2.4), Polygon((7, 3), (17, 3), (13, 12), (17, 21), (7, 21), (11, 12)));
        return new TransformedGeometry(shape, Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset, offset * 0.8));
    }

    private static GeometryImpl CreateQuestionMark()
    {
        using var builder = new PathGeometryImpl.Builder();
        builder.BeginFigure(new Point(14, 5));
        builder.ArcTo(new Point(18, 9), new Size(4, 4), 0, isLargeArc: true, SweepDirection.Clockwise);
        builder.LineTo(new Point(18, 11));
        builder.EndFigure(isClosed: false);
        var hook = (GeometryImpl)builder.ToPath().GetWidenedGeometry(new Pen(Brushes.Black, 2.4));
        return Union(hook, Box(16.8, 12.6, 2.4, 2.4));
    }

    private static GeometryImpl CreateNo()
    {
        var ring = (GeometryImpl)PathGeometryImpl.FromEllipse(new Rect(3.5, 3.5, 17, 17)).GetWidenedGeometry(new Pen(Brushes.Black, 2.6));
        var bar = (GeometryImpl)PathGeometryImpl.FromLine(new Point(6, 6), new Point(18, 18)).GetWidenedGeometry(new Pen(Brushes.Black, 2.6));
        return Union(ring, bar);
    }

    private static TransformedGeometry CreateDoubleArrow(double degrees)
    {
        GeometryImpl arrow = Union(Polygon((1, 12), (7, 6.5), (7, 17.5)), Polygon((23, 12), (17, 6.5), (17, 17.5)), Box(6, 10.9, 12, 2.2));
        return new TransformedGeometry(
            arrow, Matrix.CreateTranslation(-12, -12) * Matrix.CreateRotation(degrees * Math.PI / 180) * Matrix.CreateTranslation(12, 12));
    }

    private static PathGeometryImpl Box(double x, double y, double width, double height, double radius = 0) =>
        PathGeometryImpl.FromRectangle(new RoundedRect(new Rect(x, y, width, height), radius));

    private static PathGeometryImpl Polygon(params ReadOnlySpan<(double X, double Y)> corners)
    {
        using var builder = new PathGeometryImpl.Builder();
        builder.BeginFigure(new Point(corners[0].X, corners[0].Y));
        foreach ((double x, double y) in corners[1..])
        {
            builder.LineTo(new Point(x, y));
        }

        builder.EndFigure(isClosed: true);
        return builder.ToPath();
    }

    private static GeometryImpl Union(params ReadOnlySpan<GeometryImpl> shapes)
    {
        GeometryImpl result = shapes[0];
        foreach (GeometryImpl shape in shapes[1..])
        {
            result = GeometryImpl.Combine(result, shape, GeometryCombineMode.Union);
        }

        return result;
    }
}
