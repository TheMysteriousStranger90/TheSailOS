namespace TheSailOS.Core.Sound;

/// <summary>
/// Makes a sound quieter, because Cosmos always drives the card at full level, and mixes an alarm into it, because the
/// card plays only one sound at a time.
/// </summary>
internal sealed class VolumeSource(ISoundSource source, Func<int> getVolume) : ISoundSource
{
    private readonly short[] _mixed = new short[4096];
    private volatile ISoundSource? _overlay;

    public int SampleRate => source.SampleRate;

    /// <summary>Plays a second sound of the same rate together with this one.</summary>
    public void Mix(ISoundSource overlay) => _overlay = overlay;

    public int Read(Span<short> samples)
    {
        int count = source.Read(samples);
        if (_overlay is { } overlay)
        {
            count = AddOverlay(overlay, samples, count);
        }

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

    /// <summary>The music makes room for the alarm. If the music ends, the alarm goes on.</summary>
    private int AddOverlay(ISoundSource overlay, Span<short> samples, int count)
    {
        samples[count..].Clear();
        int position = 0;
        while (position < samples.Length)
        {
            Span<short> added = _mixed.AsSpan(0, Math.Min(_mixed.Length, samples.Length - position));
            int length = overlay.Read(added);
            if (length == 0)
            {
                _overlay = null;
                break;
            }

            for (int i = 0; i < length; i++)
            {
                ref short sample = ref samples[position + i];
                sample = (short)Math.Clamp((sample / 3) + added[i], short.MinValue, short.MaxValue);
            }

            position += length;
        }

        return Math.Max(count, position);
    }
}
