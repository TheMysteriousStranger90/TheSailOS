using System.Buffers.Binary;

namespace TheSailOS.Core.Applications;

/// <summary>Finds the size of a picture at the beginning of its file, without decoding it.</summary>
public static class PictureSize
{
    /// <returns><see langword="null"/> if it is neither a PNG nor a JPEG file.</returns>
    public static (int Width, int Height)? Read(ReadOnlySpan<byte> file) => ReadPng(file) ?? ReadJpeg(file);

    private static (int Width, int Height)? ReadPng(ReadOnlySpan<byte> file)
    {
        ReadOnlySpan<byte> signature = [0x89, (byte)'P', (byte)'N', (byte)'G'];
        return file.Length >= 24 && file.StartsWith(signature)
            ? Create(BinaryPrimitives.ReadUInt32BigEndian(file[16..]), BinaryPrimitives.ReadUInt32BigEndian(file[20..]))
            : null;
    }

    private static (int Width, int Height)? ReadJpeg(ReadOnlySpan<byte> file)
    {
        if (file.Length < 4 || file[0] != 0xFF || file[1] != 0xD8)
        {
            return null;
        }

        int offset = 2;
        while (offset + 9 <= file.Length && file[offset] == 0xFF)
        {
            int marker = file[offset + 1];
            if (marker == 0xFF)
            {
                offset++;
                continue;
            }

            // The beginning of a frame of any kind. Between them are tables with other meanings.
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                return Create(BinaryPrimitives.ReadUInt16BigEndian(file[(offset + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(file[(offset + 5)..]));
            }

            offset += 2 + BinaryPrimitives.ReadUInt16BigEndian(file[(offset + 2)..]);
        }

        return null;
    }

    private static (int Width, int Height) Create(uint width, uint height) => ((int)Math.Min(width, int.MaxValue), (int)Math.Min(height, int.MaxValue));
}
