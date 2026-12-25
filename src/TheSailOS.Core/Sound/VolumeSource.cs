namespace TheSailOS.Core.Sound;

/// <summary>Makes a sound quieter. Cosmos always drives the card at full level.</summary>
internal sealed class VolumeSource(ISoundSource source, Func<int> getVolume) : ISoundSource
{
    public int SampleRate => source.SampleRate;

    public int Read(Span<short> samples)
    {
        int count = source.Read(samples);

        // The ear hears loudness roughly as a power of the level: with a straight line, half would sound almost as loud as full.
        double level = Math.Clamp(getVolume(), 0, 100) / 100.0;
        double factor = level * level;
        if (factor < 1)
        {
            foreach (ref short sample in samples[..count])
            {
                sample = (short)(sample * factor);
            }
        }

        return count;
    }
}
