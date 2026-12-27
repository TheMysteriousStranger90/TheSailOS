using System.Buffers.Binary;

namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>
/// Packs parts of the screen for a browser. It remembers what the browser already shows, so that only the difference is
/// sent. A desktop has large areas of one colour, and rows that look like the row above; both take a few bytes. The page
/// of <see cref="DesktopPage"/> unpacks it.
/// </summary>
/// <remarks>
/// An area is its place and size, four numbers of 16 bits, and then operations for its pixels, row by row:
/// <list type="bullet">
/// <item>00-3F: one pixel, the colour in this place of the table</item>
/// <item>40-7F: one pixel, each of red, green and blue is -2 to 1 away from the pixel before</item>
/// <item>80-9F: a run of the pixel before</item>
/// <item>A0-BF: a run copied from the row above</item>
/// <item>C0-DF: a run that stays as it is</item>
/// <item>E0: one pixel, red, green and blue follow</item>
/// </list>
/// The low 5 bits are the length of a run minus 1; 30 means that one byte with the length minus 31 follows, 31 that two do,
/// with the length minus 287. No run goes past the end of a row.
/// </remarks>
internal sealed class ScreenEncoder
{
    /// <summary>The most bytes one pixel can take.</summary>
    private const int LargestPixel = 4;
    private const int HeaderSize = 8;

    private const int Difference = 0x40;
    private const int SameAsLeft = 0x80;
    private const int SameAsAbove = 0xA0;
    private const int Unchanged = 0xC0;
    private const int Literal = 0xE0;

    /// <summary>All pixels are opaque.</summary>
    private const int Black = unchecked((int)0xFF000000);

    private readonly int _width;
    private readonly int[] _shown;
    private readonly int[] _table = new int[64];

    public ScreenEncoder(int width, int height)
    {
        _width = width;
        _shown = new int[width * height];
        Reset();
    }

    /// <summary>How many bytes <see cref="Encode"/> may need.</summary>
    public static int GetLargestSize(ScreenArea area) => HeaderSize + (area.Width * area.Height * LargestPixel);

    /// <summary>The browser starts with a black screen.</summary>
    public void Reset() => Array.Fill(_shown, Black);

    /// <summary>
    /// Packs one area. The picture may change meanwhile: what is read here counts as shown, and the change is reported
    /// and sent afterwards.
    /// </summary>
    /// <param name="picture">All pixels of the screen, as 0xFFRRGGBB.</param>
    /// <param name="area">The part of it.</param>
    /// <param name="target">Room for <see cref="GetLargestSize"/> bytes.</param>
    /// <returns>The number of bytes, 0 if the browser already shows this.</returns>
    public int Encode(ReadOnlySpan<int> picture, ScreenArea area, Span<byte> target)
    {
        // Rows that have not changed at the top and at the bottom cost nothing.
        while (area.Height > 0 && IsShown(picture, area, area.Y))
        {
            area = area with { Y = area.Y + 1, Height = area.Height - 1 };
        }

        while (area.Height > 0 && IsShown(picture, area, area.Y + area.Height - 1))
        {
            area = area with { Height = area.Height - 1 };
        }

        if (area.Height <= 0)
        {
            return 0;
        }

        BinaryPrimitives.WriteUInt16LittleEndian(target, (ushort)area.X);
        BinaryPrimitives.WriteUInt16LittleEndian(target[2..], (ushort)area.Y);
        BinaryPrimitives.WriteUInt16LittleEndian(target[4..], (ushort)area.Width);
        BinaryPrimitives.WriteUInt16LittleEndian(target[6..], (ushort)area.Height);
        int length = HeaderSize;
        Array.Clear(_table);
        int before = Black;
        for (int row = 0; row < area.Height; row++)
        {
            int start = ((area.Y + row) * _width) + area.X;
            Span<int> shown = _shown.AsSpan(start, area.Width);
            ReadOnlySpan<int> above = row == 0 ? default : _shown.AsSpan(start - _width, area.Width);
            length += EncodeRow(picture.Slice(start, area.Width), shown, above, ref before, target[length..]);
        }

        return length;
    }

    private bool IsShown(ReadOnlySpan<int> picture, ScreenArea area, int y)
    {
        int start = (y * _width) + area.X;
        return picture.Slice(start, area.Width).SequenceEqual(_shown.AsSpan(start, area.Width));
    }

    private int EncodeRow(ReadOnlySpan<int> row, Span<int> shown, ReadOnlySpan<int> above, ref int before, Span<byte> target)
    {
        int length = 0;
        for (int x = 0; x < row.Length;)
        {
            // Read once: another thread may be writing.
            int pixel = row[x];
            int operation = 0;
            int run = 0;
            if (pixel == shown[x])
            {
                operation = Unchanged;
                run = row[x..].CommonPrefixLength(shown[x..]);
            }

            if (!above.IsEmpty && pixel == above[x] && run < row.Length - x)
            {
                int other = row[x..].CommonPrefixLength(above[x..]);
                if (other > run)
                {
                    (operation, run) = (SameAsAbove, other);
                }
            }

            if (pixel == before && run < row.Length - x)
            {
                int other = row[x..].IndexOfAnyExcept(pixel);
                other = other < 0 ? row.Length - x : other;
                if (other > run)
                {
                    (operation, run) = (SameAsLeft, other);
                }
            }

            if (run > 0)
            {
                length += WriteRun(operation, run, target[length..]);
                switch (operation)
                {
                    case SameAsAbove:
                        above.Slice(x, run).CopyTo(shown[x..]);
                        break;
                    case SameAsLeft:
                        shown.Slice(x, run).Fill(pixel);
                        break;
                }

                x += run;
                before = shown[x - 1];
                continue;
            }

            length += WritePixel(pixel, before, target[length..]);
            shown[x++] = pixel;
            before = pixel;
        }

        return length;
    }

    private static int WriteRun(int operation, int run, Span<byte> target)
    {
        const int Short = 30;
        const int Middle = Short + 256;

        if (run <= Short)
        {
            target[0] = (byte)(operation | (run - 1));
            return 1;
        }

        if (run <= Middle)
        {
            target[0] = (byte)(operation | 30);
            target[1] = (byte)(run - Short - 1);
            return 2;
        }

        target[0] = (byte)(operation | 31);
        BinaryPrimitives.WriteUInt16LittleEndian(target[1..], (ushort)(run - Middle - 1));
        return 3;
    }

    private int WritePixel(int pixel, int before, Span<byte> target)
    {
        int red = (byte)(pixel >> 16), green = (byte)(pixel >> 8), blue = (byte)pixel;
        int place = ((red * 3) + (green * 5) + (blue * 7)) & 63;
        if (_table[place] == pixel)
        {
            target[0] = (byte)place;
            return 1;
        }

        _table[place] = pixel;
        int redStep = red - (byte)(before >> 16) + 2, greenStep = green - (byte)(before >> 8) + 2, blueStep = blue - (byte)before + 2;
        if (((redStep | greenStep | blueStep) & ~3) == 0)
        {
            target[0] = (byte)(Difference | (redStep << 4) | (greenStep << 2) | blueStep);
            return 1;
        }

        target[0] = Literal;
        target[1] = (byte)red;
        target[2] = (byte)green;
        target[3] = (byte)blue;
        return LargestPixel;
    }
}
