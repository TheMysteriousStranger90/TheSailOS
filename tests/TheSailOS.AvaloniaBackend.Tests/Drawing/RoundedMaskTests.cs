using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Tests.Drawing;

public sealed class RoundedMaskTests
{
    [Theory]
    [InlineData(200, 120, 0)]
    [InlineData(200, 120, 5)]
    [InlineData(30, 160, 4)]
    [InlineData(12, 12, 6)]
    public void At_AnySize_EqualsTheWholeShapeBlurred(int width, int height, double sigma)
    {
        var shape = new RoundedRect(new Rect(0, 0, width, height), 3, 6, 0, 5);
        int margin = BoxBlur.GetMargin(sigma);
        var bounds = new PixelRect(-margin, -margin, width + (2 * margin), height + (2 * margin));
        CoverageMask whole = CoverageMask.Create(
            new Rasterizer(), PathGeometryImpl.FromRectangle(shape).Flatten(Matrix.Identity), FillRule.NonZero, bounds);
        BoxBlur.Blur(whole.Data, bounds.Width, bounds.Height, sigma);

        IRowMask mask = RoundedMask.Get(width, height, shape, sigma).At(50, 60);

        Assert.Equal(bounds.Translate(new PixelVector(50, 60)), mask.Bounds);
        byte[] row = new byte[bounds.Width + 4];
        for (int y = 0; y < bounds.Height; y++)
        {
            mask.GetRow(mask.Bounds.X - 2, mask.Bounds.Y + y, row);

            Assert.Equal([0, 0, .. whole.Data.AsSpan(y * bounds.Width, bounds.Width), 0, 0], row);
        }
    }

    [Fact]
    public void Blur_SinglePoint_SpreadsEvenlyAndKeepsTheSum()
    {
        byte[] data = new byte[41 * 41];
        for (int y = 16; y < 25; y++)
        {
            data.AsSpan((y * 41) + 16, 9).Fill(255);
        }

        BoxBlur.Blur(data, 41, 41, 3);

        Assert.InRange(data.Sum(value => value) / 255.0, 78, 84);
        Assert.Equal(data[(20 * 41) + 10], data[(20 * 41) + 30]);
        Assert.Equal(data[(10 * 41) + 20], data[(20 * 41) + 10]);
        Assert.True(data[(20 * 41) + 20] > data[(20 * 41) + 14]);
        Assert.Equal(0, data[0]);
    }
}
