using System.Runtime.CompilerServices;

namespace TheSailOS.AvaloniaBackend.Imaging;

/// <summary>One colour of a JPEG picture: blocks of 8 × 8 frequencies, and later the bright and dark places themselves.</summary>
internal sealed class JpegComponent(int id, int horizontal, int vertical, int quantizationTable)
{
    private const int BlockSize = 64;

    /// <summary>The cosines of the transformation with 12 bits after the point.</summary>
    private const int F0298 = 1223;
    private const int F0390 = 1598;
    private const int F0541 = 2217;
    private const int F0765 = 3135;
    private const int F0899 = 3685;
    private const int F1175 = 4816;
    private const int F1501 = 6149;
    private const int F1847 = 7568;
    private const int F1961 = 8035;
    private const int F2053 = 8410;
    private const int F2562 = 10498;
    private const int F3072 = 12586;

    private short[] _frequencies = [];
    private byte[] _samples = [];

    /// <summary>The order in which the frequencies of a block are stored: the slow ones first.</summary>
    public static ReadOnlySpan<byte> ZigZag =>
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    public int Id => id;

    public int Horizontal => horizontal;

    public int Vertical => vertical;

    public int QuantizationTable => quantizationTable;

    /// <summary>The blocks that show something.</summary>
    public int Columns { get; private set; }

    public int Rows { get; private set; }

    /// <summary>All blocks in a row, with those that only fill it up.</summary>
    public int Stride { get; private set; }

    public void Allocate(int columns, int rows, int stride, int allRows)
    {
        Columns = columns;
        Rows = rows;
        Stride = stride;
        _frequencies = new short[stride * allRows * BlockSize];
    }

    public Span<short> Block(int column, int row) => _frequencies.AsSpan(((row * Stride) + column) * BlockSize, BlockSize);

    /// <summary>Turns the frequencies into samples.</summary>
    public void Transform(ushort[] quantization)
    {
        int width = Stride * 8;
        _samples = new byte[_frequencies.Length];
        Span<int> work = stackalloc int[BlockSize];
        int rows = _frequencies.Length / BlockSize / Stride;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < Stride; column++)
            {
                Transform(Block(column, row), quantization, work, _samples.AsSpan((row * 8 * width) + (column * 8)), width);
            }
        }

        _frequencies = [];
    }

    /// <summary>One row of the picture in full size. Colours with fewer samples are drawn smoothly.</summary>
    public void ReadRow(int y, Span<byte> target, int maximumHorizontal, int maximumVertical)
    {
        int width = Stride * 8;
        int height = _samples.Length / width;
        if (horizontal == maximumHorizontal && vertical == maximumVertical)
        {
            _samples.AsSpan(y * width, target.Length).CopyTo(target);
            return;
        }

        // The place of the middle of the pixel in the samples, in units of 1/256.
        int stepX = 256 * horizontal / maximumHorizontal;
        int stepY = 256 * vertical / maximumVertical;
        int placeY = Math.Max(0, (y * stepY) + (stepY / 2) - 128);
        int above = Math.Min(placeY >> 8, height - 1);
        int below = Math.Min(above + 1, Math.Min(height, Rows * 8) - 1);
        ReadOnlySpan<byte> first = _samples.AsSpan(above * width, width);
        ReadOnlySpan<byte> second = _samples.AsSpan(Math.Max(above, below) * width, width);
        int shareY = placeY & 255;
        int last = (Columns * 8) - 1;
        for (int x = 0; x < target.Length; x++)
        {
            int placeX = Math.Max(0, (x * stepX) + (stepX / 2) - 128);
            int left = Math.Min(placeX >> 8, last);
            int right = Math.Min(left + 1, last);
            int shareX = placeX & 255;
            int top = (first[left] * (256 - shareX)) + (first[right] * shareX);
            int bottom = (second[left] * (256 - shareX)) + (second[right] * shareX);
            target[x] = (byte)(((top * (256 - shareY)) + (bottom * shareY) + (1 << 15)) >> 16);
        }
    }

    /// <summary>The way of Loeffler, Ligtenberg and Moschytz: first the columns, then the rows.</summary>
    private static void Transform(ReadOnlySpan<short> block, ushort[] quantization, Span<int> work, Span<byte> target, int width)
    {
        if (block[1..].IndexOfAnyExcept((short)0) < 0)
        {
            byte flat = ToByte(((block[0] * quantization[0]) + 4) >> 3);
            for (int y = 0; y < 8; y++)
            {
                target.Slice(y * width, 8).Fill(flat);
            }

            return;
        }

        for (int x = 0; x < 8; x++)
        {
            Butterfly(
                block[x] * quantization[x], block[x + 8] * quantization[x + 8], block[x + 16] * quantization[x + 16], block[x + 24] * quantization[x + 24],
                block[x + 32] * quantization[x + 32], block[x + 40] * quantization[x + 40], block[x + 48] * quantization[x + 48], block[x + 56] * quantization[x + 56],
                work[x..], 8, 1 << 9, 10);
        }

        Span<int> line = stackalloc int[8];
        for (int y = 0; y < 8; y++)
        {
            ReadOnlySpan<int> row = work.Slice(y * 8, 8);
            Butterfly(row[0], row[1], row[2], row[3], row[4], row[5], row[6], row[7], line, 1, 1 << 16, 17);
            Span<byte> pixels = target.Slice(y * width, 8);
            for (int x = 0; x < 8; x++)
            {
                pixels[x] = ToByte(line[x]);
            }
        }
    }

    /// <summary>Eight frequencies become eight values.</summary>
    /// <param name="round">Half of what is cut off.</param>
    /// <param name="shift">How many bits are cut off.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Butterfly(int s0, int s1, int s2, int s3, int s4, int s5, int s6, int s7, Span<int> target, int step, int round, int shift)
    {
        int middle = (s2 + s6) * F0541;
        int even2 = middle - (s6 * F1847);
        int even3 = middle + (s2 * F0765);
        int even0 = (s0 + s4) << 12;
        int even1 = (s0 - s4) << 12;
        int x0 = even0 + even3 + round;
        int x3 = even0 - even3 + round;
        int x1 = even1 + even2 + round;
        int x2 = even1 - even2 + round;

        int p3 = s7 + s3;
        int p4 = s5 + s1;
        int p1 = s7 + s1;
        int p2 = s5 + s3;
        int p5 = (p3 + p4) * F1175;
        p1 = p5 - (p1 * F0899);
        p2 = p5 - (p2 * F2562);
        p3 *= -F1961;
        p4 *= -F0390;
        int odd3 = (s1 * F1501) + p1 + p4;
        int odd2 = (s3 * F3072) + p2 + p3;
        int odd1 = (s5 * F2053) + p2 + p4;
        int odd0 = (s7 * F0298) + p1 + p3;

        target[0] = (x0 + odd3) >> shift;
        target[7 * step] = (x0 - odd3) >> shift;
        target[step] = (x1 + odd2) >> shift;
        target[6 * step] = (x1 - odd2) >> shift;
        target[2 * step] = (x2 + odd1) >> shift;
        target[5 * step] = (x2 - odd1) >> shift;
        target[3 * step] = (x3 + odd0) >> shift;
        target[4 * step] = (x3 - odd0) >> shift;
    }

    private static byte ToByte(int value) => (byte)Math.Clamp(value + 128, 0, 255);
}
