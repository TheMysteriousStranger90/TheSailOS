using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Tests.Drawing;

public sealed class RegionTests
{
    [Fact]
    public void Add_ManyOverlappingRectangles_CoversEachPixelOnce()
    {
        const int Size = 40;
        var random = new Random(7);
        var region = new Region();
        int[,] expected = new int[Size, Size];
        int[,] actual = new int[Size, Size];

        for (int i = 0; i < 12; i++)
        {
            var rect = new PixelRect(random.Next(30), random.Next(30), random.Next(1, 11), random.Next(1, 11));
            region.Add(rect);
            ForEachPixel(rect, (x, y) => expected[x, y] = 1);
        }

        foreach (PixelRect rect in region.Rects)
        {
            ForEachPixel(rect, (x, y) => actual[x, y]++);
        }

        Assert.Equal(expected, actual);
        Assert.All(region.Rects, rect => Assert.True(region.Bounds.Contains(rect)));
    }

    [Fact]
    public void Add_EmptyRectangle_ChangesNothing()
    {
        var region = new Region();

        region.Add(new PixelRect(5, 5, 0, 10));

        Assert.Empty(region.Rects);
    }

    private static void ForEachPixel(PixelRect rect, Action<int, int> action)
    {
        for (int y = rect.Y; y < rect.Bottom; y++)
        {
            for (int x = rect.X; x < rect.Right; x++)
            {
                action(x, y);
            }
        }
    }
}
