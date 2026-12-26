namespace TheSailOS.Core.Sound;

/// <summary>Three short tones and a pause, again and again for a while.</summary>
/// <param name="sampleRate">The rate of whatever it is mixed with.</param>
internal sealed class AlarmSource(int sampleRate) : ISoundSource
{
    private const int Rounds = 8;
    private const int Frequency = 988;
    private const double Level = 0.45 * short.MaxValue;

    /// <summary>In seconds.</summary>
    private const double RoundLength = 1.0;
    private const double ToneLength = 0.11;
    private const double ToneDistance = 0.18;
    private const int Tones = 3;
    private const double Fade = 0.008;

    private long _position;

    public int SampleRate => sampleRate;

    public int Read(Span<short> samples)
    {
        int count = (int)Math.Min(samples.Length / SoundFormat.Channels, (long)(Rounds * RoundLength * sampleRate) - _position);
        for (int i = 0; i < count; i++, _position++)
        {
            double time = (double)_position / sampleRate;
            double inRound = time % RoundLength;
            double inTone = inRound % ToneDistance;
            bool isSounding = inRound < Tones * ToneDistance && inTone < ToneLength;
            double strength = isSounding ? Math.Min(1, Math.Min(inTone, ToneLength - inTone) / Fade) : 0;
            short sample = (short)(Math.Sin(2 * Math.PI * Frequency * time) * strength * Level);
            samples[SoundFormat.Channels * i] = sample;
            samples[(SoundFormat.Channels * i) + 1] = sample;
        }

        return count * SoundFormat.Channels;
    }
}
