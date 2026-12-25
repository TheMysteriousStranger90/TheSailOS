using Avalonia.Input;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Platform;

namespace TheSailOS.AvaloniaBackend.Tests.Platform;

public sealed class PointerShapeTests
{
    private const int Size = 40;
    private const int Background = unchecked((int)0xFF808080);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(20, 20)]
    [InlineData(39, 39)]
    public void DrawOver_AtAnyPlace_ChangesOnlyTheAreaOnTheScreen(int x, int y)
    {
        PointerShape shape = PointerShapes.Get(new CursorImpl(StandardCursorType.Cross), 1);
        PixelBuffer frame = CreateFrame();
        int[] screen = [.. frame.Pixels];

        shape.DrawOver(frame, screen, x, y);

        Assert.NotEqual(frame.Pixels, screen);
        for (int i = 0; i < screen.Length; i++)
        {
            if (!shape.GetArea(x, y).Contains(new Avalonia.PixelPoint(i % Size, i / Size)))
            {
                Assert.Equal(Background, screen[i]);
            }
        }
    }

    [Fact]
    public void Get_EveryStandardShape_HasAHotSpotAndGrowsWithTheScale()
    {
        foreach (StandardCursorType type in Enum.GetValues<StandardCursorType>())
        {
            PointerShape normal = PointerShapes.Get(new CursorImpl(type), 1);
            PointerShape large = PointerShapes.Get(new CursorImpl(type), 2);

            bool isHidden = type == StandardCursorType.None;
            Assert.Equal(isHidden, !normal.Image.Pixels.Any(pixel => pixel != 0));
            Assert.Equal(isHidden, normal.HotSpotX >= normal.Image.Width || normal.HotSpotY >= normal.Image.Height);
            Assert.Equal(2 * normal.Image.Width, large.Image.Width);
        }
    }

    private static PixelBuffer CreateFrame()
    {
        var frame = new PixelBuffer(Size, Size);
        frame.Pixels.AsSpan().Fill(Background);
        return frame;
    }
}
