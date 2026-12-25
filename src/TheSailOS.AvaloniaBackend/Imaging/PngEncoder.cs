using System.Buffers.Binary;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Imaging;

/// <summary>Writes PNG files without compressing them: Cosmos can only decompress.</summary>
internal static class PngEncoder
{
    private const int MaximumBlock = 65535;
    private static readonly uint[] s_crcTable = CreateCrcTable();

    public static void Encode(PixelBuffer image, Stream target)
    {
        byte[] rows = GetRows(image);
        using var data = new MemoryStream();

        // The header of zlib, then blocks that are stored as they are.
        data.Write([0x78, 0x01]);
        for (int offset = 0; offset < rows.Length; offset += MaximumBlock)
        {
            int length = Math.Min(MaximumBlock, rows.Length - offset);
            bool isLast = offset + length == rows.Length;
            data.Write([(byte)(isLast ? 1 : 0), (byte)length, (byte)(length >> 8), (byte)~length, (byte)(~length >> 8)]);
            data.Write(rows, offset, length);
        }

        byte[] checksum = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(checksum, GetAdler32(rows));
        data.Write(checksum);

        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), image.Height);
        header[8] = 8;
        header[9] = 6;

        target.Write(PngDecoder.Signature);
        WriteChunk(target, "IHDR"u8, header);
        WriteChunk(target, "IDAT"u8, data.ToArray());
        WriteChunk(target, "IEND"u8, []);
    }

    /// <summary>The rows with straight alpha; each begins with 0, which means "not filtered".</summary>
    private static byte[] GetRows(PixelBuffer image)
    {
        byte[] rows = new byte[image.Height * ((4 * image.Width) + 1)];
        int position = 0;
        for (int y = 0; y < image.Height; y++)
        {
            position++;
            foreach (int pixel in image.Row(y))
            {
                uint alpha = (uint)pixel >> 24;
                rows[position++] = Straight((uint)pixel >> 16, alpha);
                rows[position++] = Straight((uint)pixel >> 8, alpha);
                rows[position++] = Straight((uint)pixel, alpha);
                rows[position++] = (byte)alpha;
            }
        }

        return rows;

        static byte Straight(uint channel, uint alpha) =>
            alpha == 0 ? (byte)0 : (byte)Math.Min(255, (((channel & 0xFF) * 255) + (alpha / 2)) / alpha);
    }

    private static void WriteChunk(Stream target, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        target.Write(number);
        target.Write(type);
        target.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~UpdateCrc(UpdateCrc(uint.MaxValue, type), data));
        target.Write(number);
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte value in data)
        {
            crc = s_crcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc;
    }

    private static uint GetAdler32(byte[] data)
    {
        const uint Modulus = 65521;
        uint a = 1, b = 0;
        foreach (byte value in data)
        {
            a = (a + value) % Modulus;
            b = (b + a) % Modulus;
        }

        return (b << 16) | a;
    }

    private static uint[] CreateCrcTable()
    {
        uint[] table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            uint value = i;
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            }

            table[i] = value;
        }

        return table;
    }
}
