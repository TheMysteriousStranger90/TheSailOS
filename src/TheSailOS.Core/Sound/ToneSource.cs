namespace TheSailOS.Core.Sound;

/// <summary>A sine tone. It fades in and out for a few milliseconds, because a hard edge clicks.</summary>
internal sealed class ToneSource(int frequency, int milliseconds) : ISoundSource
{
    private const int FadeFrames = SoundFormat.DefaultSampleRate / 200;
    private const double Level = 0.5 * short.MaxValue;

    private readonly long _length = (long)milliseconds * SoundFormat.DefaultSampleRate / 1000;
    private long _position;

    public int SampleRate => SoundFormat.DefaultSampleRate;

    public int Read(Span<short> samples)
    {
        int count = (int)Math.Min(samples.Length / SoundFormat.Channels, _length - _position);
        for (int i = 0; i < count; i++, _position++)
        {
            double fade = Math.Min(1, Math.Min(_position, _length - _position) / (double)FadeFrames);
            double angle = 2 * Math.PI * frequency * _position / SoundFormat.DefaultSampleRate;
            short sample = (short)(Math.Sin(angle) * fade * Level);
            samples[SoundFormat.Channels * i] = sample;
            samples[(SoundFormat.Channels * i) + 1] = sample;
        }

        return count * SoundFormat.Channels;
    }
}
