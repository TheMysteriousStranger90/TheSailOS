using System.Buffers.Binary;

namespace TheSailOS.Core.Sound;

/// <summary>
/// Reads an uncompressed WAV file and converts it on the way: Cosmos plays only 16-bit stereo and refuses
/// the rest. One channel goes to both sides, and a rate the card does not know is recalculated.
/// </summary>
public sealed class WaveSource : ISoundSource
{
    private const int RiffHeaderLength = 12;
    private const int ChunkHeaderLength = 8;
    private const int PcmFormat = 1;
    private const int ExtensibleFormat = 0xFFFE;

    private readonly byte[] _file;
    private readonly int _start;
    private readonly int _frameCount;
    private readonly int _channels;
    private readonly int _bytesPerSample;
    private readonly double _step;
    private double _position;

    private WaveSource(byte[] file, int start, int length, int channels, int bitsPerSample, int sampleRate)
    {
        _file = file;
        _start = start;
        _channels = channels;
        _bytesPerSample = bitsPerSample / 8;
        _frameCount = length / (channels * _bytesPerSample);
        SampleRate = SoundFormat.SampleRates.Contains(sampleRate) ? sampleRate : SoundFormat.DefaultSampleRate;
        _step = (double)sampleRate / SampleRate;
        Duration = TimeSpan.FromSeconds((double)_frameCount / sampleRate);
    }

    public int SampleRate { get; }

    public TimeSpan Duration { get; }

    /// <exception cref="InvalidDataException">This is not a WAV file that can be played.</exception>
    public static WaveSource Parse(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);

        ReadOnlySpan<byte> data = file;
        if (data.Length < RiffHeaderLength || !data[..4].SequenceEqual("RIFF"u8) || !data[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("This is not a WAV file.");
        }

        int channels = 0, bitsPerSample = 0, sampleRate = 0;
        for (long offset = RiffHeaderLength; offset + ChunkHeaderLength <= data.Length;)
        {
            ReadOnlySpan<byte> header = data[(int)offset..];
            long length = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
            int start = (int)offset + ChunkHeaderLength;
            int available = (int)Math.Min(length, data.Length - start);

            if (header[..4].SequenceEqual("fmt "u8) && available >= 16)
            {
                ReadOnlySpan<byte> format = data.Slice(start, available);
                int encoding = BinaryPrimitives.ReadUInt16LittleEndian(format);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
                sampleRate = BinaryPrimitives.ReadInt32LittleEndian(format[4..]);
                bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(format[14..]);
                if (encoding is not (PcmFormat or ExtensibleFormat)
                    || channels is < 1 or > 8
                    || bitsPerSample is not (8 or 16 or 24 or 32)
                    || sampleRate is < 1000 or > 384000)
                {
                    throw new InvalidDataException("Only uncompressed WAV files with 8 to 32 bits can be played.");
                }
            }
            else if (header[..4].SequenceEqual("data"u8) && channels > 0)
            {
                return new WaveSource(file, start, available, channels, bitsPerSample, sampleRate);
            }

            // Chunks start at even positions.
            offset = start + length + (length & 1);
        }

        throw new InvalidDataException("The WAV file has no sound in it.");
    }

    public int Read(Span<short> samples)
    {
        int count = 0;
        while (count + SoundFormat.Channels <= samples.Length && _position < _frameCount)
        {
            int frame = (int)_position;
            double fraction = _position - frame;
            int next = Math.Min(frame + 1, _frameCount - 1);
            for (int side = 0; side < SoundFormat.Channels; side++)
            {
                int channel = Math.Min(side, _channels - 1);
                int sample = GetSample(frame, channel);
                samples[count++] = fraction == 0 ? (short)sample : (short)(sample + ((GetSample(next, channel) - sample) * fraction));
            }

            _position += _step;
        }

        return count;
    }

    /// <summary>A sample as 16 bits, whatever the file has.</summary>
    private int GetSample(int frame, int channel)
    {
        ReadOnlySpan<byte> bytes = _file.AsSpan(_start + (((frame * _channels) + channel) * _bytesPerSample), _bytesPerSample);
        return _bytesPerSample switch
        {
            // 8-bit files are the only ones without a sign.
            1 => (bytes[0] - 128) << 8,
            2 => BinaryPrimitives.ReadInt16LittleEndian(bytes),
            _ => BinaryPrimitives.ReadInt16LittleEndian(bytes[^2..]),
        };
    }
}
