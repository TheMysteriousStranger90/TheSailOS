namespace TheSailOS.AvaloniaBackend.Imaging;

/// <summary>Codes of up to 16 bits. Most have at most 9 and are looked up at once.</summary>
internal sealed class JpegHuffmanTable
{
    public const int QuickBits = 9;

    private readonly int[] _maximum = new int[17];
    private readonly int[] _offset = new int[17];
    private readonly byte[] _values;

    /// <param name="counts">How many codes there are of each length.</param>
    /// <param name="values">What they mean, the shortest first.</param>
    public JpegHuffmanTable(ReadOnlySpan<byte> counts, ReadOnlySpan<byte> values)
    {
        _values = values.ToArray();
        int code = 0;
        int index = 0;
        for (int length = 1; length <= 16; length++)
        {
            int count = counts[length - 1];
            if (code + count > 1 << length)
            {
                throw new InvalidDataException("The JPEG file is damaged.");
            }

            _offset[length] = index - code;
            _maximum[length] = count > 0 ? code + count - 1 : -1;
            for (int i = 0; i < count && length <= QuickBits; i++)
            {
                int first = (code + i) << (QuickBits - length);
                Quick.AsSpan(first, 1 << (QuickBits - length)).Fill((ushort)((length << 8) | _values[index + i]));
            }

            index += count;
            code = (code + count) << 1;
        }
    }

    /// <summary>For the next 9 bits: the length of the code in the upper byte and its meaning, or 0 for a longer code.</summary>
    public ushort[] Quick { get; } = new ushort[1 << QuickBits];

    /// <returns>The meaning, or -1 if the code of this length does not exist.</returns>
    public int Find(int code, int length) => code <= _maximum[length] ? _values[_offset[length] + code] : -1;
}
