using TheSailOS.Core.Applications.Drawing;

namespace TheSailOS.Core.Tests.Applications;

public sealed class PictureTests
{
    private const int Red = unchecked((int)0xFFFF0000);
    private const int Blue = unchecked((int)0xFF0000FF);
    private readonly Picture _picture = new(12, 8);

    [Fact]
    public void Pencil_FastMovement_LeavesNoGaps()
    {
        _picture.Begin(DrawingTool.Pencil, 1, 1, Red, 5);
        _picture.Continue(10, 4);
        _picture.End();

        for (int x = 1; x <= 10; x++)
        {
            Assert.Contains(Red, Enumerable.Range(0, 8).Select(y => _picture[x, y]));
        }

        Assert.Equal(Picture.White, _picture[0, 0]);
    }

    [Fact]
    public void Rectangle_WhileDrawing_ShowsOnlyTheLastShape()
    {
        _picture.Begin(DrawingTool.Rectangle, 1, 1, Red, 1);
        _picture.Continue(10, 7);
        PixelArea changed = _picture.Continue(4, 4);
        _picture.End();

        Assert.Equal(["............", ".####.......", ".#..#.......", ".#..#.......", ".####.......", "............", "............", "............"], Draw());
        Assert.Equal(new PixelArea(1, 1, 11, 8), changed);
    }

    [Fact]
    public void Ellipse_IsRoundAndEmptyInside()
    {
        var picture = new Picture(41, 41);
        picture.Begin(DrawingTool.Ellipse, 0, 0, Red, 3);
        picture.Continue(40, 40);
        picture.End();

        Assert.Equal(Picture.White, picture[0, 0]);
        Assert.Equal(Picture.White, picture[20, 20]);
        Assert.Equal(Red, picture[20, 1]);
        Assert.Equal(Red, picture[39, 20]);
        Assert.NotEqual(Picture.White, picture[6, 6]);
    }

    [Fact]
    public void Fill_ClosedShape_StaysInside()
    {
        _picture.Begin(DrawingTool.Rectangle, 2, 1, Red, 1);
        _picture.Continue(8, 6);
        _picture.Begin(DrawingTool.Fill, 4, 3, Blue, 1);
        _picture.End();

        Assert.Equal(Blue, _picture[7, 5]);
        Assert.Equal(Red, _picture[2, 1]);
        Assert.Equal(Picture.White, _picture[0, 0]);
        Assert.Equal(5 * 4, _picture.Pixels.ToArray().Count(pixel => pixel == Blue));
    }

    [Fact]
    public void Fill_BesideASoftLine_LeavesNoLightEdge()
    {
        var picture = new Picture(60, 60);
        picture.Begin(DrawingTool.Brush, -5, -5, Blue, 6);
        picture.Continue(70, 50);
        picture.Begin(DrawingTool.Fill, 55, 5, Red, 1);
        picture.End();

        // Above the line nothing is nearly white any more.
        Assert.DoesNotContain(Enumerable.Range(20, 40).Select(x => picture[x, 5]), pixel => (pixel & 0xFF) > 0x20);
        Assert.Equal(Picture.White, picture[5, 55]);
    }

    [Fact]
    public void Fill_LargePictureWithCorners_ReachesEverything()
    {
        var picture = new Picture(600, 400);
        for (int x = 20; x < 600; x += 40)
        {
            picture.Begin(DrawingTool.Line, x, x % 80 == 20 ? 0 : 10, Red, 1);
            picture.Continue(x, x % 80 == 20 ? 389 : 399);
        }

        picture.Begin(DrawingTool.Fill, 0, 0, Blue, 1);
        picture.End();

        Assert.DoesNotContain(Picture.White, picture.Pixels.ToArray());
    }

    [Fact]
    public void Undo_StrokesAndClear_BringsEachBack()
    {
        string[] empty = Draw();
        _picture.Begin(DrawingTool.Brush, 5, 4, Red, 4);
        _picture.Continue(8, 4);
        _picture.End();
        string[] stroke = Draw();
        _picture.Clear();
        Assert.Equal(empty, Draw());

        _picture.Undo();
        Assert.Equal(stroke, Draw());
        _picture.Undo();
        Assert.Equal(empty, Draw());
        Assert.False(_picture.CanUndo);
        _picture.Redo();
        Assert.Equal(stroke, Draw());
        _picture.Redo();
        Assert.Equal(empty, Draw());
    }

    [Theory]
    [InlineData(DrawingTool.Pencil)]
    [InlineData(DrawingTool.Brush)]
    [InlineData(DrawingTool.Eraser)]
    [InlineData(DrawingTool.Fill)]
    [InlineData(DrawingTool.Line)]
    [InlineData(DrawingTool.Rectangle)]
    [InlineData(DrawingTool.Ellipse)]
    public void Draw_OutsideOfThePicture_DoesNoHarm(DrawingTool tool)
    {
        foreach ((int x, int y) in new[] { (-50, -50), (500, 3), (3, 500), (-9, 4) })
        {
            PixelArea area = _picture.Begin(tool, x, y, Red, 20);
            area = area.Union(_picture.Continue(-x, 200 - y));
            _picture.End();
            Assert.True(area.IsEmpty || area.Intersect(new PixelArea(0, 0, 12, 8)) == area);
        }
    }

    [Fact]
    public void Undo_ManyLargeSteps_KeepsTheMemoryLimited()
    {
        var picture = new Picture(1000, 1000);
        for (int i = 0; i < 20; i++)
        {
            picture.Clear();
        }

        int count = 0;
        for (; picture.CanUndo; count++)
        {
            picture.Undo();
        }

        Assert.Equal(6, count);
    }

    private string[] Draw() =>
        [.. Enumerable.Range(0, _picture.Height).Select(y => string.Concat(Enumerable.Range(0, _picture.Width).Select(x => _picture[x, y] == Picture.White ? '.' : '#')))];
}
