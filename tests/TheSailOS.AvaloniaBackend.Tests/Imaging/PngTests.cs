using System.Buffers.Binary;
using System.IO.Compression;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Imaging;

namespace TheSailOS.AvaloniaBackend.Tests.Imaging;

public sealed class PngTests
{
    private const byte Gray = 0;
    private const byte Rgb = 2;
    private const byte Indexed = 3;
    private const byte GrayAlpha = 4;
    private const byte RgbAlpha = 6;

    private static readonly byte[] s_threeRows = [1, 2, 3, 4, 5, 6, 7, 8, 9];

    public static TheoryData<byte, byte, byte[], uint, uint> Formats => new()
    {
        { Gray, 1, [0b01000000], 0xFF000000, 0xFFFFFFFF },
        { Gray, 2, [0b01100000], 0xFF555555, 0xFFAAAAAA },
        { Gray, 4, [0x3C], 0xFF333333, 0xFFCCCCCC },
        { Gray, 8, [10, 200], 0xFF0A0A0A, 0xFFC8C8C8 },
        { Gray, 16, [10, 99, 200, 99], 0xFF0A0A0A, 0xFFC8C8C8 },
        { Rgb, 8, [1, 2, 3, 4, 5, 6], 0xFF010203, 0xFF040506 },
        { Rgb, 16, [1, 0, 2, 0, 3, 0, 4, 0, 5, 0, 6, 0], 0xFF010203, 0xFF040506 },
        { GrayAlpha, 8, [100, 255, 100, 0], 0xFF646464, 0 },
        { RgbAlpha, 8, [255, 0, 0, 255, 255, 255, 255, 128], 0xFFFF0000, 0x80808080 },
        { RgbAlpha, 16, [255, 0, 0, 0, 0, 0, 255, 0, 255, 0, 255, 0, 255, 0, 128, 0], 0xFFFF0000, 0x80808080 },
    };

    [Theory]
    [MemberData(nameof(Formats))]
    public void Decode_EachColourTypeAndDepth_GivesPremultipliedPixels(byte type, byte depth, byte[] row, uint first, uint second)
    {
        PixelBuffer image = PngDecoder.Decode(CreatePng(2, 1, depth, type, [0, .. row]));

        Assert.Equal(first, (uint)image.Pixels[0]);
        Assert.Equal(second, (uint)image.Pixels[1]);
    }

    [Fact]
    public void Decode_PaletteWithTransparency_LooksUpColours()
    {
        byte[] file = CreatePng(4, 1, 2, Indexed, [0, 0b00011011], palette: [9, 9, 9, 255, 0, 0, 0, 255, 0, 0, 0, 255], transparency: [255, 0]);

        PixelBuffer image = PngDecoder.Decode(file);

        Assert.Equal([0xFF090909, 0u, 0xFF00FF00, 0xFF0000FF], image.Pixels.Select(pixel => (uint)pixel));
    }

    [Fact]
    public void Decode_ColourMarkedAsTransparent_LeavesItOut()
    {
        byte[] file = CreatePng(2, 1, 8, Rgb, [0, 1, 2, 3, 4, 5, 6], transparency: [0, 4, 0, 5, 0, 6]);

        PixelBuffer image = PngDecoder.Decode(file);

        Assert.Equal([0xFF010203, 0u], image.Pixels.Select(pixel => (uint)pixel));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Decode_EachFilter_RestoresTheRows(byte filter)
    {
        // Three rows of three grey pixels, filtered as an encoder does it.
        byte[] rows = new byte[12];
        for (int y = 0; y < 3; y++)
        {
            rows[4 * y] = filter;
            for (int x = 0; x < 3; x++)
            {
                int left = x > 0 ? s_threeRows[(3 * y) + x - 1] : 0;
                int above = y > 0 ? s_threeRows[(3 * (y - 1)) + x] : 0;
                int corner = x > 0 && y > 0 ? s_threeRows[(3 * (y - 1)) + x - 1] : 0;
                int guess = left + above - corner;
                int nearest = new[] { left, above, corner }.MinBy(value => Math.Abs(guess - value));
                int predicted = filter switch { 1 => left, 2 => above, 3 => (left + above) / 2, 4 => nearest, _ => 0 };
                rows[(4 * y) + 1 + x] = (byte)(s_threeRows[(3 * y) + x] - predicted);
            }
        }

        PixelBuffer image = PngDecoder.Decode(CreatePng(3, 3, 8, Gray, rows));

        Assert.Equal(s_threeRows, image.Pixels.Select(pixel => (byte)pixel));
    }

    [Fact]
    public void Decode_InterlacedImage_PutsEveryPixelInItsPlace()
    {
        // 5 x 5 pixels, each with its own number, in the order of the seven passes.
        byte[] rows =
        [
            0, 0, 0, 4, 0, 20, 24, 0, 2, 0, 22, 0, 10, 12, 14, 0, 1, 3, 0, 11, 13, 0, 21, 23,
            0, 5, 6, 7, 8, 9, 0, 15, 16, 17, 18, 19,
        ];

        PixelBuffer image = PngDecoder.Decode(CreatePng(5, 5, 8, Gray, rows, isInterlaced: true));

        Assert.Equal(Enumerable.Range(0, 25), image.Pixels.Select(pixel => pixel & 0xFF));
    }

    [Fact]
    public void Decode_DamagedFiles_ThrowsInvalidData()
    {
        byte[] file = CreatePng(20, 20, 8, Gray, new byte[21 * 20]);
        byte[] tooFewRows = CreatePng(20, 20, 8, Gray, new byte[21]);
        byte[] huge = CreatePng(100_000, 100_000, 8, RgbAlpha, [0]);
        byte[] unknownFilter = CreatePng(1, 1, 8, Gray, [7, 0]);

        Assert.Throws<InvalidDataException>(() => PngDecoder.Decode(file[..^30]));
        Assert.Throws<InvalidDataException>(() => PngDecoder.Decode(tooFewRows));
        Assert.Throws<InvalidDataException>(() => PngDecoder.Decode(huge));
        Assert.Throws<InvalidDataException>(() => PngDecoder.Decode(unknownFilter));
        Assert.Throws<InvalidDataException>(() => PngDecoder.Decode([.. PngDecoder.Signature]));
    }

    [Fact]
    public void Encode_LargeImage_CanBeDecodedAgain()
    {
        // More than one stored block of 65535 bytes.
        var image = new PixelBuffer(200, 150);
        for (int i = 0; i < image.Pixels.Length; i++)
        {
            image.Pixels[i] = (int)(0xFF000000 | (uint)(i * 7919 & 0xFFFFFF));
        }

        image.Pixels[5] = 0;
        using var file = new MemoryStream();

        PngEncoder.Encode(image, file);

        Assert.Equal(image.Pixels, PngDecoder.Decode(file.ToArray()).Pixels);
    }

    private static byte[] CreatePng(
        int width, int height, byte depth, byte type, byte[] rows, byte[]? palette = null, byte[]? transparency = null, bool isInterlaced = false)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(rows);
        }

        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        (header[8], header[9], header[12]) = (depth, type, (byte)(isInterlaced ? 1 : 0));

        // The picture may be split into chunks at any place.
        byte[] data = compressed.ToArray();
        return
        [
            .. PngDecoder.Signature,
            .. Chunk("IHDR"u8, header),
            .. palette is null ? [] : Chunk("PLTE"u8, palette),
            .. transparency is null ? [] : Chunk("tRNS"u8, transparency),
            .. Chunk("IDAT"u8, data[..3]),
            .. Chunk("IDAT"u8, data[3..]),
            .. Chunk("IEND"u8, []),
        ];
    }

    /// <summary>With an empty checksum, which the decoder does not look at.</summary>
    private static byte[] Chunk(ReadOnlySpan<byte> type, byte[] data)
    {
        byte[] length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        return [.. length, .. type, .. data, 0, 0, 0, 0];
    }
}
