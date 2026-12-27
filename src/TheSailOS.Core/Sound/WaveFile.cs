using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace TheSailOS.Core.Sound;

/// <summary>Writes sounds as uncompressed WAV files.</summary>
public static class WaveFile
{
    private const int HeaderLength = 44;
    private const int BytesPerFrame = SoundFormat.Channels * sizeof(short);

    /// <summary>Reads a sound to its end.</summary>
    public static byte[] Create(ISoundSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var file = new List<byte>(new byte[HeaderLength]);
        short[] buffer = new short[4096];
        for (int count = source.Read(buffer); count > 0; count = source.Read(buffer))
        {
            // The processors on which this runs keep numbers in the order of the file.
            file.AddRange(MemoryMarshal.AsBytes(buffer.AsSpan(0, count)));
        }

        Span<byte> header = CollectionsMarshal.AsSpan(file)[..HeaderLength];
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], file.Count - 8);
        "WAVEfmt "u8.CopyTo(header[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(header[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(header[22..], SoundFormat.Channels);
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], source.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], source.SampleRate * BytesPerFrame);
        BinaryPrimitives.WriteInt16LittleEndian(header[32..], BytesPerFrame);
        BinaryPrimitives.WriteInt16LittleEndian(header[34..], 16);
        "data"u8.CopyTo(header[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[40..], file.Count - HeaderLength);
        return [.. file];
    }
}
