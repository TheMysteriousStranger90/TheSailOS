using System.Buffers.Binary;

namespace TheSailOS.Core.Tests.Network.Remote.Screen;

/// <summary>Unpacks what the server sends, as the script of the page does.</summary>
internal sealed class ScreenDecoder(int width, int height)
{
    private const int Black = unchecked((int)0xFF000000);

    public int[] Pixels { get; } = [.. Enumerable.Repeat(Black, width * height)];

    /// <returns>How many bytes the area took.</returns>
    public int Decode(ReadOnlySpan<byte> data)
    {
        int left = BinaryPrimitives.ReadUInt16LittleEndian(data), top = BinaryPrimitives.ReadUInt16LittleEndian(data[2..]);
        int columns = BinaryPrimitives.ReadUInt16LittleEndian(data[4..]), rows = BinaryPrimitives.ReadUInt16LittleEndian(data[6..]);
        int[] table = new int[64];
        int before = Black, place = 8;
        for (int y = top; y < top + rows; y++)
        {
            for (int x = left; x < left + columns;)
            {
                int at = (y * width) + x, operation = data[place++];
                if (operation is >= 0x80 and < 0xE0)
                {
                    int run = (operation & 31) switch
                    {
                        30 => 31 + data[place++],
                        31 => 287 + data[place++] + (data[place++] << 8),
                        int small => small + 1,
                    };
                    for (int i = at; i < at + run; i++)
                    {
                        Pixels[i] = (operation >> 5) switch { 4 => before, 5 => Pixels[i - width], _ => Pixels[i] };
                    }

                    x += run;
                    before = Pixels[at + run - 1];
                    continue;
                }

                int red = (byte)(before >> 16), green = (byte)(before >> 8), blue = (byte)before;
                if (operation < 0x40)
                {
                    before = table[operation];
                }
                else
                {
                    (red, green, blue) = operation == 0xE0
                        ? (data[place++], data[place++], data[place++])
                        : ((byte)(red + ((operation >> 4) & 3) - 2), (byte)(green + ((operation >> 2) & 3) - 2), (byte)(blue + (operation & 3) - 2));
                    before = Black | (red << 16) | (green << 8) | blue;
                    table[((red * 3) + (green * 5) + (blue * 7)) & 63] = before;
                }

                Pixels[at] = before;
                x++;
            }
        }

        return place;
    }
}
