using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Tests.Rendering;

public sealed class DrawingContextTests : IDisposable
{
    private const uint White = 0xFFFFFFFF;
    private const uint Red = 0xFFFF0000;
    private static readonly Rect s_square = new(20, 20, 20, 20);

    private readonly PixelBuffer _target = new(60, 60);
    private readonly DrawingContextImpl _context;

    public DrawingContextTests()
    {
        _target.Pixels.AsSpan().Fill(unchecked((int)White));
        _context = new DrawingContextImpl(_target);
    }

    [Fact]
    public void PushOpacity_OverlappingShapes_FadeAsOnePicture()
    {
        _context.PushOpacity(0.5, null);
        Fill(new Rect(0, 0, 30, 30), Colors.Red);
        Fill(new Rect(10, 10, 30, 30), Colors.Red);
        _context.PopOpacity();

        Assert.Equal(At(5, 5), At(20, 20));
        AssertNear(0xFFFF7F7F, At(20, 20));
        Assert.Equal(White, At(50, 50));
    }

    [Fact]
    public void PushOpacity_Zero_DrawsNothing()
    {
        _context.PushOpacity(0, null);
        Fill(s_square, Colors.Red);
        _context.PopOpacity();

        Assert.All(_target.Pixels, pixel => Assert.Equal(White, (uint)pixel));
    }

    [Fact]
    public void PushOpacityMask_Gradient_FadesAlongIt()
    {
        var mask = new ImmutableLinearGradientBrush(
            [new ImmutableGradientStop(0, Colors.Black), new ImmutableGradientStop(1, Colors.Transparent)],
            endPoint: new RelativePoint(1, 0, RelativeUnit.Relative));

        _context.PushOpacityMask(mask, new Rect(0, 0, 60, 60));
        Fill(new Rect(0, 0, 60, 60), Colors.Red);
        _context.PopOpacityMask();

        Assert.InRange(Green(1, 30), 0, 12);
        Assert.InRange(Green(30, 30), 120, 136);
        Assert.InRange(Green(58, 30), 243, 255);
    }

    [Fact]
    public void DrawRectangle_OuterShadow_LiesAroundTheShapeOnly()
    {
        var shadow = new BoxShadow { Blur = 8, Color = Colors.Black };

        _context.DrawRectangle(null, null, new RoundedRect(s_square), new BoxShadows(shadow));

        Assert.Equal(White, At(30, 30));
        Assert.InRange(Green(30, 18), 100, 220);
        Assert.True(Green(30, 18) < Green(30, 15));
        Assert.Equal(White, At(30, 2));
    }

    [Fact]
    public void DrawRectangle_InnerShadow_StaysInside()
    {
        var shadow = new BoxShadow { Blur = 8, Color = Colors.Black, IsInset = true };

        _context.DrawRectangle(new ImmutableSolidColorBrush(Colors.White), null, new RoundedRect(s_square), new BoxShadows(shadow));

        Assert.Equal(White, At(30, 19));
        Assert.InRange(Green(30, 20), 100, 220);
        Assert.True(Green(30, 20) < Green(30, 30));
    }

    [Fact]
    public void DrawRectangle_ShadowOfATurnedShape_TurnsToo()
    {
        _context.Transform = Matrix.CreateTranslation(-30, -30) * Matrix.CreateRotation(Math.PI / 4) * Matrix.CreateTranslation(30, 30);

        _context.DrawRectangle(null, null, new RoundedRect(s_square), new BoxShadows(new BoxShadow { Blur = 4, Color = Colors.Black }));

        // The corner of the square points upwards now; where its corner was there is nothing.
        Assert.True(Green(30, 14) < 250);
        Assert.Equal(White, At(16, 16));
    }

    [Fact]
    public void PushEffect_Blur_SoftensEdgesAndKeepsTheMiddle()
    {
        _context.PushEffect(new Rect(5, 5, 50, 50), new ImmutableBlurEffect(6));
        Fill(s_square, Colors.Red);
        _context.PopEffect();

        Assert.InRange(Green(30, 18), 100, 250);
        Assert.InRange(Green(30, 22), 5, 200);
        Assert.InRange(Green(30, 30), 0, 5);
    }

    [Fact]
    public void PushEffect_DropShadow_AppearsBehindTheContent()
    {
        _context.PushEffect(null, new ImmutableDropShadowEffect(8, 8, 0, Colors.Blue, 1));
        Fill(s_square, Colors.Red);
        _context.PopEffect();

        Assert.Equal(Red, At(30, 30));
        AssertNear(0xFF0000FF, At(45, 45));
        Assert.Equal(White, At(15, 15));
    }

    [Fact]
    public void PushClip_Region_DrawsInItsPartsAndReportsThem()
    {
        var region = new RegionImpl();
        region.Region.Add(new PixelRect(0, 0, 10, 10));
        region.Region.Add(new PixelRect(40, 40, 10, 10));

        _context.PushClip(region);
        _context.Clear(Colors.Red);
        Fill(new Rect(5, 5, 40, 40), Colors.Blue);
        _context.PopClip();

        Assert.Equal((Red, 0xFF0000FFu, White), (At(2, 2), At(7, 7), At(20, 20)));
        Assert.Equal(0xFF0000FF, At(42, 42));
        Assert.Equal([new PixelRect(0, 0, 10, 10), new PixelRect(40, 40, 10, 10)], _context.Painted.Rects);
    }

    [Fact]
    public void PushGeometryClip_WithinAnother_AllowsOnlyTheCommonPart()
    {
        _context.PushGeometryClip(PathGeometryImpl.FromEllipse(new Rect(0, 0, 40, 40)));
        _context.PushGeometryClip(PathGeometryImpl.FromEllipse(new Rect(20, 0, 40, 40)));
        Fill(new Rect(0, 0, 60, 60), Colors.Red);
        _context.PopGeometryClip();
        _context.PopGeometryClip();

        Assert.Equal((White, Red, White), (At(10, 20), At(30, 20), At(50, 20)));
    }

    [Theory]
    [InlineData(BitmapInterpolationMode.None, 0xFFFF0000, 0xFF0000FF)]
    [InlineData(BitmapInterpolationMode.LowQuality, 0xFF8F0070, 0xFF700090)]
    public void DrawBitmap_Enlarged_FollowsTheInterpolation(BitmapInterpolationMode mode, uint left, uint right)
    {
        var bitmap = new BitmapImpl(new PixelSize(2, 1), new Vector(96, 96));
        bitmap.Buffer.Pixels[0] = unchecked((int)Red);
        bitmap.Buffer.Pixels[1] = unchecked((int)0xFF0000FF);

        _context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = mode });
        _context.DrawBitmap(bitmap, 1, new Rect(0, 0, 2, 1), new Rect(0, 0, 16, 8));
        _context.PopRenderOptions();

        AssertNear(left, At(7, 4));
        AssertNear(right, At(8, 4));
        Assert.Equal(White, At(16, 4));
    }

    [Fact]
    public void DrawBitmap_MuchSmaller_MixesAllPixels()
    {
        // A chessboard: a renderer that skips pixels would show only one of its colours.
        var bitmap = new BitmapImpl(new PixelSize(64, 64), new Vector(96, 96));
        for (int i = 0; i < bitmap.Buffer.Pixels.Length; i++)
        {
            bitmap.Buffer.Pixels[i] = unchecked((int)(((i % 64) + (i / 64)) % 2 == 0 ? White : 0xFF000000));
        }

        _context.DrawBitmap(bitmap, 1, new Rect(0, 0, 64, 64), new Rect(0, 0, 16, 16));

        Assert.InRange(Green(8, 8), 124, 131);
    }

    public void Dispose() => _context.Dispose();

    private void Fill(Rect rect, Color color) => _context.DrawRectangle(new ImmutableSolidColorBrush(color), null, new RoundedRect(rect));

    private uint At(int x, int y) => (uint)_target.Row(y)[x];

    private int Green(int x, int y) => (int)((At(x, y) >> 8) & 0xFF);

    private static void AssertNear(uint expected, uint actual)
    {
        for (int shift = 0; shift < 32; shift += 8)
        {
            int difference = (int)((expected >> shift) & 0xFF) - (int)((actual >> shift) & 0xFF);
            Assert.True(Math.Abs(difference) <= 3, $"Expected about {expected:X8}, got {actual:X8}.");
        }
    }
}
