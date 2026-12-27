namespace TheSailOS.AvaloniaBackend.Tests.Imaging;

/// <summary>
/// Writes JPEG files for the tests, in one pass or progressively. Its code tables are simple instead of short: nearly
/// every meaning has 8 bits.
/// </summary>
internal sealed class JpegWriter(int width, int height, Func<int, int, (int Red, int Green, int Blue)> picture)
{
    private const int Quantizer = 2;
    private const int QuickCodes = 254;

    private static readonly int[] s_zigZag =
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    private readonly List<byte> _file = [0xFF, 0xD8];
    private readonly List<Component> _components = [];
    private int _bits;
    private int _bitCount;

    public bool IsGray { get; init; }

    /// <summary>The colours have a quarter of the samples.</summary>
    public bool IsSubsampled { get; init; }

    public bool IsProgressive { get; init; }

    public int RestartInterval { get; init; }

    public int Orientation { get; init; }

    private int McuSize => IsSubsampled ? 16 : 8;

    private int McusPerRow => (width + McuSize - 1) / McuSize;

    private int McuRows => (height + McuSize - 1) / McuSize;

    public byte[] Write()
    {
        CreateComponents();
        if (Orientation > 0)
        {
            Segment(0xE1, [.. "Exif\0\0MM\0*\0\0\0\b\0\u0001"u8, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)Orientation, 0, 0, 0, 0, 0, 0]);
        }

        Segment(0xDB, [0, .. Enumerable.Repeat((byte)Quantizer, 64)]);
        Segment(IsProgressive ? 0xC2 : 0xC0,
        [
            8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, (byte)_components.Count,
            .. _components.SelectMany(component => new[] { component.Id, (byte)((component.Factor << 4) | component.Factor), (byte)0 }),
        ]);
        byte[] table = [0, 0, 0, 0, 0, 0, 0, QuickCodes, 0, 0, 0, 0, 0, 0, 0, 2, .. Enumerable.Range(0, 256).Select(value => (byte)value)];
        Segment(0xC4, [0x00, .. table, 0x10, .. table]);
        if (RestartInterval > 0)
        {
            Segment(0xDD, [(byte)(RestartInterval >> 8), (byte)RestartInterval]);
        }

        if (!IsProgressive)
        {
            Scan(_components, 0, 63, 0, 0);
        }
        else
        {
            // The order of common programs: rough values, then more frequencies, then one more bit twice.
            Scan(_components, 0, 0, 0, 1);
            foreach (Component component in _components)
            {
                Scan([component], 1, 5, 0, 2);
                Scan([component], 6, 63, 0, 2);
                Scan([component], 1, 63, 2, 1);
            }

            Scan(_components, 0, 0, 1, 0);
            foreach (Component component in _components)
            {
                Scan([component], 1, 63, 1, 0);
            }
        }

        _file.AddRange([0xFF, 0xD9]);
        return [.. _file];
    }

    private void CreateComponents()
    {
        for (int i = 0; i < (IsGray ? 1 : 3); i++)
        {
            int factor = IsSubsampled && i == 0 ? 2 : 1;
            int step = IsSubsampled ? 2 / factor : 1;
            int stride = McusPerRow * factor;
            int rows = McuRows * factor;
            var component = new Component((byte)(i + 1), factor, stride, (width + (8 * step) - 1) / (8 * step), (height + (8 * step) - 1) / (8 * step), new int[stride * rows][]);
            for (int block = 0; block < component.Blocks.Length; block++)
            {
                component.Blocks[block] = Transform(i, block % stride * 8, block / stride * 8, step);
            }

            _components.Add(component);
        }
    }

    private int[] Transform(int color, int left, int top, int step)
    {
        double[,] samples = new double[8, 8];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                for (int i = 0; i < step * step; i++)
                {
                    int placeX = Math.Min(((left + x) * step) + (i % step), width - 1);
                    int placeY = Math.Min(((top + y) * step) + (i / step), height - 1);
                    (int red, int green, int blue) = picture(placeX, placeY);
                    samples[y, x] += color switch
                    {
                        0 => (0.299 * red) + (0.587 * green) + (0.114 * blue) - 128,
                        1 => (-0.168736 * red) - (0.331264 * green) + (0.5 * blue),
                        _ => (0.5 * red) - (0.418688 * green) - (0.081312 * blue),
                    } / (step * step);
                }
            }
        }

        int[] result = new int[64];
        for (int v = 0; v < 8; v++)
        {
            for (int u = 0; u < 8; u++)
            {
                double sum = 0;
                for (int y = 0; y < 8; y++)
                {
                    for (int x = 0; x < 8; x++)
                    {
                        sum += samples[y, x] * Math.Cos(((2 * x) + 1) * u * Math.PI / 16) * Math.Cos(((2 * y) + 1) * v * Math.PI / 16);
                    }
                }

                double scale = (u == 0 ? Math.Sqrt(0.5) : 1) * (v == 0 ? Math.Sqrt(0.5) : 1) / 4;
                result[(v * 8) + u] = (int)Math.Round(sum * scale / Quantizer);
            }
        }

        return result;
    }

    private void Segment(int marker, byte[] data) =>
        _file.AddRange([0xFF, (byte)marker, (byte)((data.Length + 2) >> 8), (byte)(data.Length + 2), .. data]);

    private void Scan(IReadOnlyList<Component> components, int first, int last, int highBit, int lowBit)
    {
        Segment(0xDA, [(byte)components.Count, .. components.SelectMany(component => new byte[] { component.Id, 0 }), (byte)first, (byte)last, (byte)((highBit << 4) | lowBit)]);
        int[] previous = new int[components.Count];
        bool isAlone = components.Count == 1;
        int columns = isAlone ? components[0].Columns : McusPerRow;
        int rows = isAlone ? components[0].Rows : McuRows;
        for (int piece = 0; piece < columns * rows; piece++)
        {
            if (RestartInterval > 0 && piece > 0 && piece % RestartInterval == 0)
            {
                Flush();
                _file.AddRange([0xFF, (byte)(0xD0 + (((piece / RestartInterval) - 1) % 8))]);
                Array.Clear(previous);
            }

            for (int i = 0; i < components.Count; i++)
            {
                Component component = components[i];
                int factor = isAlone ? 1 : component.Factor;
                for (int part = 0; part < factor * factor; part++)
                {
                    int column = (piece % columns * factor) + (part % factor);
                    int row = (piece / columns * factor) + (part / factor);
                    Block(component.Blocks[(row * component.Stride) + column], ref previous[i], first, last, highBit, lowBit);
                }
            }
        }

        Flush();
    }

    private void Block(int[] block, ref int previous, int first, int last, int highBit, int lowBit)
    {
        if (first == 0)
        {
            int value = block[0] >> lowBit;
            if (highBit > 0)
            {
                Put(value & 1, 1);
            }
            else
            {
                Number(value - previous, 0);
                previous = value;
            }

            first = 1;
        }

        if (last == 0)
        {
            return;
        }

        // What a frequency was before this pass, and what it is after it. Negative numbers are cut towards zero.
        int Now(int index) => block[s_zigZag[index]] / (1 << lowBit);
        bool WasThere(int index) => highBit > 0 && block[s_zigZag[index]] / (1 << highBit) != 0;

        int zeros = 0;
        var corrections = new List<int>();
        int end = last;
        while (end >= first && (Now(end) == 0 || WasThere(end)))
        {
            end--;
        }

        for (int i = first; i <= end; i++)
        {
            int now = Now(i);
            if (WasThere(i))
            {
                corrections.Add(Math.Abs(now) & 1);
            }
            else if (now == 0)
            {
                if (++zeros == 16)
                {
                    Code(0xF0);
                    Corrections();
                    zeros = 0;
                }
            }
            else if (highBit > 0)
            {
                Code((zeros << 4) | 1);
                Put(now > 0 ? 1 : 0, 1);
                Corrections();
                zeros = 0;
            }
            else
            {
                Number(now, zeros);
                zeros = 0;
            }
        }

        if (end < last)
        {
            Code(0);
            for (int i = end + 1; i <= last; i++)
            {
                if (WasThere(i))
                {
                    corrections.Add(Math.Abs(Now(i)) & 1);
                }
            }
        }

        Corrections();

        void Corrections()
        {
            corrections.ForEach(bit => Put(bit, 1));
            corrections.Clear();
        }
    }

    private void Number(int value, int zeros)
    {
        int size = 32 - int.LeadingZeroCount(Math.Abs(value));
        Code((zeros << 4) | size);
        Put(value < 0 ? value + (1 << size) - 1 : value, size);
    }

    private void Code(int meaning)
    {
        if (meaning < QuickCodes)
        {
            Put(meaning, 8);
        }
        else
        {
            Put((QuickCodes << 8) + meaning - QuickCodes, 16);
        }
    }

    private void Put(int value, int count)
    {
        for (int i = count - 1; i >= 0; i--)
        {
            _bits = (_bits << 1) | ((value >> i) & 1);
            if (++_bitCount == 8)
            {
                _file.Add((byte)_bits);
                if (_bits == 0xFF)
                {
                    _file.Add(0);
                }

                _bits = _bitCount = 0;
            }
        }
    }

    private void Flush()
    {
        while (_bitCount > 0)
        {
            Put(1, 1);
        }
    }

    private sealed record Component(byte Id, int Factor, int Stride, int Columns, int Rows, int[][] Blocks);
}
