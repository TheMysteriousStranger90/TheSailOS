using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;
using TheSailOS.AvaloniaBackend.Text;

namespace TheSailOS.AvaloniaBackend.Tests.Text;

public sealed class GlyphOutlineTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MakeBold_LetterWithAHole_GrowsAndKeepsTheHole(bool isReversed)
    {
        // An "o" out of two squares; fonts let the outside turn in one way or the other.
        var letter = new FlatPath();
        AddSquare(letter, 50, 150, isReversed);
        AddSquare(letter, 80, 120, !isReversed);

        GeometryImpl bold = GlyphOutline.MakeBold(letter);

        Assert.True(bold.FillContains(new Point(65, 100)));
        Assert.True(bold.FillContains(new Point(46, 100)), "The outside has not grown.");
        Assert.True(bold.FillContains(new Point(84, 100)), "The hole has not become smaller.");
        Assert.False(bold.FillContains(new Point(100, 100)), "The hole is gone.");
        Assert.False(bold.FillContains(new Point(40, 100)));
    }

    private static void AddSquare(FlatPath path, double from, double to, bool isReversed)
    {
        Point[] corners = [new(from, from), new(to, from), new(to, to), new(from, to)];
        if (isReversed)
        {
            Array.Reverse(corners);
        }

        path.Begin(corners[0]);
        path.LineTo(corners[1]);
        path.LineTo(corners[2]);
        path.LineTo(corners[3]);
        path.End(isClosed: true);
    }
}
