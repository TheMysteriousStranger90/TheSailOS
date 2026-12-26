using TheSailOS.Core.Network.Remote.Screen;

namespace TheSailOS.Core.Tests.Network.Remote.Screen;

public sealed class ScreenEncoderTests
{
    private const int Width = 700;
    private const int Height = 40;
    private readonly int[] _picture = [.. Enumerable.Repeat(unchecked((int)0xFF202023), Width * Height)];
    private readonly ScreenEncoder _encoder = new(Width, Height);
    private readonly ScreenDecoder _decoder = new(Width, Height);

    [Fact]
    public void Encode_OneColour_TakesFewBytes()
    {
        Assert.InRange(Send(new ScreenArea(0, 0, Width, Height)), 9, 200);
        Assert.Equal(_picture, _decoder.Pixels);
    }

    [Fact]
    public void Encode_NothingNew_TakesNone()
    {
        Send(new ScreenArea(0, 0, Width, Height));

        Assert.Equal(0, Send(new ScreenArea(0, 0, Width, Height)));

        _picture[(20 * Width) + 5] = -1;
        Assert.InRange(Send(new ScreenArea(0, 0, Width, Height)), 9, 24);
        Assert.Equal(_picture, _decoder.Pixels);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Encode_AnyPicture_ComesOutAgain(int seed)
    {
        Send(new ScreenArea(0, 0, Width, Height));
        var random = new Random(seed);
        for (int round = 0; round < 60; round++)
        {
            var area = new ScreenArea(random.Next(Width - 1), random.Next(Height - 1), 0, 0);
            area = area with { Width = random.Next(1, Width - area.X + 1), Height = random.Next(1, Height - area.Y + 1) };
            int kind = random.Next(4);
            int colour = random.Next();
            for (int y = area.Y; y < area.Y + area.Height; y++)
            {
                for (int x = area.X; x < area.X + area.Width; x++)
                {
                    _picture[(y * Width) + x] = unchecked((int)0xFF000000) | (0xFFFFFF & kind switch
                    {
                        0 => colour,
                        1 => random.Next(), // noise, the worst there is
                        2 => (x / 3 * 0x010101) + y, // a gradient that wraps around
                        _ => random.Next(5) == 0 ? colour : _picture[(y * Width) + x],
                    });
                }
            }

            Assert.InRange(Send(area), 0, ScreenEncoder.GetLargestSize(area));
            Assert.Equal(_picture, _decoder.Pixels);
        }
    }

    private int Send(ScreenArea area)
    {
        byte[] bytes = new byte[ScreenEncoder.GetLargestSize(area)];
        int length = _encoder.Encode(_picture, area, bytes);
        Assert.Equal(length, length == 0 ? 0 : _decoder.Decode(bytes));
        return length;
    }
}
