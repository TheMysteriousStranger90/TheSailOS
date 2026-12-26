using System.Buffers.Binary;

namespace TheSailOS.AvaloniaBackend.Imaging;

/// <summary>Finds out how a camera was held. Everything else in the data of a camera is ignored.</summary>
internal static class ExifOrientation
{
    private const int EntryLength = 12;
    private const ushort OrientationTag = 0x0112;

    /// <returns>A number from 1 to 8, or <see langword="null"/>.</returns>
    public static int? Read(ReadOnlySpan<byte> data)
    {
        if (!data.StartsWith("Exif\0\0"u8) || data.Length < 14)
        {
            return null;
        }

        ReadOnlySpan<byte> file = data[6..];
        bool isLittleEndian = file[0] == 'I';
        uint directory = isLittleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(file[4..]) : BinaryPrimitives.ReadUInt32BigEndian(file[4..]);
        if (directory > file.Length - 2)
        {
            return null;
        }

        int count = ReadNumber(file[(int)directory..], isLittleEndian);
        for (int i = 0; i < count; i++)
        {
            int start = (int)directory + 2 + (i * EntryLength);
            if (start + EntryLength > file.Length)
            {
                return null;
            }

            if (ReadNumber(file[start..], isLittleEndian) == OrientationTag)
            {
                return ReadNumber(file[(start + 8)..], isLittleEndian);
            }
        }

        return null;
    }

    private static ushort ReadNumber(ReadOnlySpan<byte> data, bool isLittleEndian) =>
        isLittleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(data) : BinaryPrimitives.ReadUInt16BigEndian(data);
}
