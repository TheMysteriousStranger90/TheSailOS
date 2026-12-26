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

    /// <summary>A file of nothing but empty chunks must not keep the disk busy.</summary>
    private const int MaximumChunks = 1000;
    private const int PcmFormat = 1;
    private const int ExtensibleFormat = 0xFFFE;

    /// <summary>Room for the frames of one read. The card asks for about a thousand at a time.</summary>
    private readonly byte[] _raw = new byte[64 * 1024];
    private readonly ISoundData _data;
    private readonly long _start;
    private readonly long _frameCount;
    private readonly int _frameSize;
    private readonly int _channels;
    private readonly int _bytesPerSample;
    private readonly double _step;
    private double _position;

    /// <summary>The frame to go on with, or -1. Another thread reads the sound meanwhile.</summary>
    private long _wanted = -1;

    private WaveSource(ISoundData data, long start, long length, int channels, int bitsPerSample, int sampleRate)
    {
        _data = data;
        _start = start;
        _channels = channels;
        _bytesPerSample = bitsPerSample / 8;
        _frameSize = channels * _bytesPerSample;
        _frameCount = length / _frameSize;
        SampleRate = SoundFormat.SampleRates.Contains(sampleRate) ? sampleRate : SoundFormat.DefaultSampleRate;
        _step = (double)sampleRate / SampleRate;
        Duration = TimeSpan.FromSeconds((double)_frameCount / sampleRate);
    }

    public int SampleRate { get; }

    public TimeSpan Duration { get; }

    /// <summary>What is read next. It can be set while the sound is playing.</summary>
    public TimeSpan Position
    {
        get => Duration * Math.Clamp((Interlocked.Read(ref _wanted) is >= 0 and long wanted ? wanted : Volatile.Read(ref _position)) / Math.Max(1, _frameCount), 0, 1);
        set => Interlocked.Exchange(ref _wanted, _frameCount == 0 ? -1 : (long)(Math.Clamp(value / Duration, 0, 1) * _frameCount));
    }

    /// <summary>Whether everything was read.</summary>
    public bool IsAtEnd => Interlocked.Read(ref _wanted) < 0 && Volatile.Read(ref _position) >= _frameCount;

    /// <summary>How loud the parts of the sound are, from 0 to 1, for a picture of it.</summary>
    /// <param name="count">The number of parts of the same length.</param>
    public IReadOnlyList<double> GetLevels(int count)
    {
        // A long sound is not read as a whole for a picture of some hundred points.
        const int LargestPart = 16 * 1024;

        var levels = new double[count];
        byte[] bytes = new byte[Math.Clamp(((_frameCount / Math.Max(1, count)) + 1) * _frameSize, _frameSize, LargestPart)];
        for (int part = 0; part < count; part++)
        {
            long start = _frameCount * part / count;
            long end = _frameCount * (part + 1) / count;
            int wanted = (int)Math.Min((end - start) * _frameSize, bytes.Length / _frameSize * _frameSize);
            int read = _data.Read(_start + (start * _frameSize), bytes.AsSpan(0, wanted));
            for (int at = 0; at + _frameSize <= read; at += _frameSize)
            {
                levels[part] = Math.Max(levels[part], Math.Abs(GetSample(bytes, at)) / (double)short.MaxValue);
            }
        }

        return levels;
    }

    /// <exception cref="InvalidDataException">This is not a WAV file that can be played.</exception>
    public static WaveSource Parse(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Open(new SoundMemory(file));
    }

    /// <exception cref="InvalidDataException">This is not a WAV file that can be played.</exception>
    internal static WaveSource Open(ISoundData data)
    {
        Span<byte> header = stackalloc byte[16];
        if (data.Read(0, header[..RiffHeaderLength]) < RiffHeaderLength || !header[..4].SequenceEqual("RIFF"u8) || !header[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("This is not a WAV file.");
        }

        int channels = 0, bitsPerSample = 0, sampleRate = 0;
        int chunks = 0;
        for (long offset = RiffHeaderLength; offset + ChunkHeaderLength <= data.Length && chunks < MaximumChunks; chunks++)
        {
            if (data.Read(offset, header[..ChunkHeaderLength]) < ChunkHeaderLength)
            {
                break;
            }

            long length = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
            long start = offset + ChunkHeaderLength;
            long available = Math.Min(length, data.Length - start);
            bool isFormat = header[..4].SequenceEqual("fmt "u8);
            if (header[..4].SequenceEqual("data"u8) && channels > 0)
            {
                return new WaveSource(data, start, available, channels, bitsPerSample, sampleRate);
            }

            if (isFormat && available >= 16 && data.Read(start, header) == header.Length)
            {
                int encoding = BinaryPrimitives.ReadUInt16LittleEndian(header);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
                sampleRate = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
                bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
                if (encoding is not (PcmFormat or ExtensibleFormat)
                    || channels is < 1 or > 8
                    || bitsPerSample is not (8 or 16 or 24 or 32)
                    || sampleRate is < 1000 or > 384000)
                {
                    throw new InvalidDataException("Only uncompressed WAV files with 8 to 32 bits can be played.");
                }
            }

            // Chunks start at even positions.
            offset = start + length + (length & 1);
        }

        throw new InvalidDataException("The WAV file has no sound in it.");
    }

    public int Read(Span<short> samples)
    {
        long wanted = Interlocked.Exchange(ref _wanted, -1);
        if (wanted >= 0)
        {
            _position = wanted;
        }

        // So many frames of the card need no more frames of the file than there is room for.
        int frames = (int)Math.Min(samples.Length / SoundFormat.Channels, ((_raw.Length / _frameSize) - 2) / Math.Max(1, _step));
        long first = (long)_position;
        if (frames == 0 || first >= _frameCount)
        {
            return 0;
        }

        long last = Math.Min(_frameCount - 1, (long)(_position + (_step * (frames - 1))) + 1);
        Span<byte> raw = _raw.AsSpan(0, (int)(last - first + 1) * _frameSize);
        if (!_data.TryGet(_start + (first * _frameSize), raw))
        {
            if (_data.IsBroken)
            {
                _position = _frameCount;
                return 0;
            }

            // The disk is late. Silence for a moment, then it goes on at the same place.
            samples[..(frames * SoundFormat.Channels)].Clear();
            return frames * SoundFormat.Channels;
        }

        int count = 0;
        for (; frames > 0 && _position < _frameCount; frames--)
        {
            int frame = (int)((long)_position - first);
            double fraction = _position - (long)_position;
            int next = (int)Math.Min(frame + 1, last - first);
            for (int side = 0; side < SoundFormat.Channels; side++)
            {
                int channel = Math.Min(side, _channels - 1) * _bytesPerSample;
                int sample = GetSample(raw, (frame * _frameSize) + channel);
                samples[count++] = fraction == 0 ? (short)sample : (short)(sample + ((GetSample(raw, (next * _frameSize) + channel) - sample) * fraction));
            }

            _position += _step;
        }

        return count;
    }

    /// <summary>A sample as 16 bits, whatever the file has.</summary>
    private int GetSample(ReadOnlySpan<byte> frames, int offset)
    {
        ReadOnlySpan<byte> bytes = frames.Slice(offset, _bytesPerSample);
        return _bytesPerSample switch
        {
            // 8-bit files are the only ones without a sign.
            1 => (bytes[0] - 128) << 8,
            2 => BinaryPrimitives.ReadInt16LittleEndian(bytes),
            _ => BinaryPrimitives.ReadInt16LittleEndian(bytes[^2..]),
        };
    }
}
