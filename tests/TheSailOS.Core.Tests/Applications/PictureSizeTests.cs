using TheSailOS.Core.Applications;

namespace TheSailOS.Core.Tests.Applications;

public sealed class PictureSizeTests
{
    [Fact]
    public void Read_BeginningOfAPicture_GivesItsSize()
    {
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 1, 44, 0, 0, 0, 200, 8, 6];

        // Between the beginning and the size stands a segment with bytes that look like a size.
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 8, 0xFF, 0xC0, 9, 9, 9, 9, 0xFF, 0xC2, 0, 17, 8, 0, 200, 1, 44, 3, 1, 0x22, 0];

        Assert.Equal((300, 200), PictureSize.Read(png));
        Assert.Equal((300, 200), PictureSize.Read(jpeg));
        Assert.Null(PictureSize.Read(jpeg.AsSpan(0, 14)));
        Assert.Null(PictureSize.Read("<html>"u8));
        Assert.Null(PictureSize.Read([]));
    }
}
