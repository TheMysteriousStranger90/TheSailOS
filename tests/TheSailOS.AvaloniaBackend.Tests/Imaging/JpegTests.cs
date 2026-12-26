using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Imaging;

namespace TheSailOS.AvaloniaBackend.Tests.Imaging;

public sealed class JpegTests
{
    [Theory]
    [InlineData(48, 32)]
    [InlineData(61, 45)]
    [InlineData(1, 1)]
    public void Decode_EveryKind_ShowsThePicture(int width, int height)
    {
        foreach (bool isProgressive in new[] { false, true })
        {
            foreach (bool isSubsampled in new[] { false, true })
            {
                foreach (int interval in new[] { 0, 3 })
                {
                    byte[] file = new JpegWriter(width, height, Paint) { IsProgressive = isProgressive, IsSubsampled = isSubsampled, RestartInterval = interval }.Write();

                    PixelBuffer picture = JpegDecoder.Decode(file);

                    Assert.Equal((width, height), (picture.Width, picture.Height));
                    double difference = Compare(picture, Paint);
                    Assert.True(difference < 3, $"progressive {isProgressive}, subsampled {isSubsampled}, interval {interval}: {difference}");
                }
            }
        }
    }

    [Fact]
    public void Decode_GrayPicture_HasThreeEqualColors()
    {
        PixelBuffer picture = JpegDecoder.Decode(new JpegWriter(40, 24, Paint) { IsGray = true, IsProgressive = true }.Write());

        Assert.All(picture.Pixels, pixel => Assert.True((pixel & 255) == ((pixel >> 8) & 255) && (pixel & 255) == ((pixel >> 16) & 255)));
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 1, 1)]
    [InlineData(4, 0, 1)]
    [InlineData(5, 0, 0)]
    [InlineData(6, 1, 0)]
    [InlineData(7, 1, 1)]
    [InlineData(8, 0, 1)]
    public void Decode_CameraHeldInAnyWay_PutsTheTopWhereItBelongs(int orientation, int right, int bottom)
    {
        // The light place is stored at the top left.
        PixelBuffer picture = JpegDecoder.Decode(new JpegWriter(32, 16, static (x, y) => x < 8 && y < 8 ? (255, 255, 255) : (0, 0, 0)) { Orientation = orientation }.Write());

        Assert.Equal(orientation >= 5 ? (16, 32) : (32, 16), (picture.Width, picture.Height));
        int place = picture.Row(bottom * (picture.Height - 1))[right * (picture.Width - 1)];
        Assert.True((place & 255) > 200);
        Assert.True((picture.Row((1 - bottom) * (picture.Height - 1))[(1 - right) * (picture.Width - 1)] & 255) < 50);
    }

    [Fact]
    public void Decode_DamagedFile_NeverDoesAnythingWorseThanFailing()
    {
        byte[] file = new JpegWriter(61, 45, Paint) { IsProgressive = true, IsSubsampled = true }.Write();
        var random = new Random(1);
        for (int i = 0; i < 400; i++)
        {
            byte[] damaged = i % 4 == 0 ? file[..random.Next(4, file.Length)] : [.. file];
            for (int j = 0; j < 3; j++)
            {
                damaged[random.Next(2, damaged.Length)] = (byte)random.Next(256);
            }

            try
            {
                JpegDecoder.Decode(damaged);
            }
            catch (InvalidDataException)
            {
                // That is how it should fail.
            }
        }
    }

    [Fact]
    public void Decode_FileThatIsCutOff_ShowsItsBeginning()
    {
        byte[] file = new JpegWriter(64, 64, Paint).Write();

        PixelBuffer picture = JpegDecoder.Decode(file[..(file.Length / 2)]);

        (int red, int green, int blue) = Paint(4, 4);
        int pixel = picture.Row(4)[4];
        Assert.InRange(Math.Abs(((pixel >> 16) & 255) - red) + Math.Abs(((pixel >> 8) & 255) - green) + Math.Abs((pixel & 255) - blue), 0, 20);
    }

    private static (int Red, int Green, int Blue) Paint(int x, int y) =>
        (128 + (int)(100 * Math.Sin(x / 9.0)), 128 + (int)(100 * Math.Cos(y / 7.0)), Math.Clamp(60 + (2 * (x + y)), 0, 255));

    private static double Compare(PixelBuffer picture, Func<int, int, (int Red, int Green, int Blue)> expected)
    {
        double sum = 0;
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                (int red, int green, int blue) = expected(x, y);
                int pixel = picture.Row(y)[x];
                sum += Math.Abs(((pixel >> 16) & 255) - red) + Math.Abs(((pixel >> 8) & 255) - green) + Math.Abs((pixel & 255) - blue);
            }
        }

        return sum / 3 / picture.Pixels.Length;
    }
}
