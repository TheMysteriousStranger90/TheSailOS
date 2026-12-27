using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Tests.Drawing;

public sealed class PixelMathTests
{
    [Theory]
    [InlineData(0xFFFFFFFF, 255, 0xFFFFFFFF)]
    [InlineData(0xFFFFFFFF, 0, 0x00000000)]
    [InlineData(0xFFFFFFFF, 128, 0x80808080)]
    [InlineData(0xFF102030, 255, 0xFF102030)]
    public void Scale_AnyFactor_MultipliesEveryChannel(uint pixel, uint factor, uint expected)
    {
        Assert.Equal(expected, PixelMath.Scale(pixel, factor));
    }

    [Fact]
    public void Over_HalfTransparentWhiteOnBlack_GivesGrey()
    {
        uint source = PixelMath.Premultiply(Colors.White, 0.5);

        uint result = PixelMath.Over(0xFF000000, source);

        Assert.Equal(0xFF808080, result);
    }

    [Fact]
    public void Over_OpaqueDestination_StaysOpaque()
    {
        for (uint alpha = 0; alpha <= 255; alpha++)
        {
            uint source = PixelMath.Scale(0xFF336699, alpha);

            Assert.Equal(255u, PixelMath.Over(0xFFABCDEF, source) >> 24);
        }
    }
}
