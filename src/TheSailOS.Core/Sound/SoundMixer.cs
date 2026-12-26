namespace TheSailOS.Core.Sound;

/// <summary>
/// Plays several sounds as one, because the card takes only one: music, and over it the short sounds of the system.
/// It also makes them quieter, since Cosmos always drives the card at full level. The card reads it on its own thread.
/// </summary>
/// <param name="sampleRate">The rate of the card. All sounds must have it.</param>
/// <param name="getVolume">The volume of everything, from 0 to 100.</param>
/// <param name="getEffectsVolume">The volume of the tones compared with the rest, from 0 to 100.</param>
internal sealed class SoundMixer(int sampleRate, Func<int> getVolume, Func<int> getEffectsVolume) : ISoundSource
{
    /// <summary>More at once would only be noise.</summary>
    private const int MaximumEffects = 8;

    /// <summary>How loud the music stays while something else wants to be heard.</summary>
    private const double UnderTone = 0.5;
    private const double UnderAlarm = 1.0 / 3;

    /// <summary>In seconds. A sudden step would click.</summary>
    private const double FadeTime = 0.03;

    private readonly Lock _lock = new();
    private readonly List<ISoundSource> _effects = new(MaximumEffects);
    private readonly short[] _buffer = new short[4096];
    private readonly double _fadeStep = 1 / (FadeTime * sampleRate);
    private ISoundSource? _music;
    private double _musicLevel = 1;
    private bool _isFinished;

    public int SampleRate => sampleRate;

    /// <summary>What plays under the short sounds, or <see langword="null"/>.</summary>
    public ISoundSource? Music
    {
        get
        {
            lock (_lock)
            {
                return _music;
            }
        }
    }

    /// <summary>Plays this instead of the music before, without a gap.</summary>
    /// <returns>False if the mixer has come to its end; then the card needs a new one.</returns>
    public bool TryPlay(ISoundSource music)
    {
        lock (_lock)
        {
            _music = _isFinished ? null : music;
            return !_isFinished;
        }
    }

    /// <summary>Plays a short sound together with everything else.</summary>
    /// <returns>False if the mixer has come to its end.</returns>
    public bool TryAdd(ISoundSource effect)
    {
        lock (_lock)
        {
            if (_isFinished)
            {
                return false;
            }

            // Two alarms at the same time are still one alarm.
            if (effect is AlarmSource)
            {
                _effects.RemoveAll(static other => other is AlarmSource);
            }

            if (_effects.Count < MaximumEffects)
            {
                _effects.Add(effect);
            }

            return true;
        }
    }

    /// <summary>Ends the music, if it is still this. The short sounds go on.</summary>
    public void Remove(ISoundSource music)
    {
        lock (_lock)
        {
            if (_music == music)
            {
                _music = null;
            }
        }
    }

    public int Read(Span<short> samples)
    {
        lock (_lock)
        {
            samples = samples[..Math.Min(samples.Length, _buffer.Length)];

            // The ear hears loudness roughly as a power of the level: with a straight line, half would sound almost as loud as full.
            double volume = Square(getVolume());
            int length = ReadMusic(samples, volume);
            samples[length..].Clear();
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                double level = _effects[i] is AlarmSource ? volume : volume * Square(getEffectsVolume());
                int count = Fill(_effects[i], _buffer.AsSpan(0, samples.Length));
                for (int at = 0; at < count; at++)
                {
                    samples[at] = (short)Math.Clamp(samples[at] + (_buffer[at] * level), short.MinValue, short.MaxValue);
                }

                length = Math.Max(length, count);
                if (count < samples.Length)
                {
                    _effects.RemoveAt(i);
                }
            }

            _isFinished = length == 0;
            return length;
        }
    }

    private static double Square(int percent)
    {
        double level = Math.Clamp(percent, 0, 100) / 100.0;
        return level * level;
    }

    /// <summary>A source may give less than it was asked for before it ends.</summary>
    private static int Fill(ISoundSource source, Span<short> samples)
    {
        int length = 0;
        while (length < samples.Length && source.Read(samples[length..]) is > 0 and int count)
        {
            length += count;
        }

        return length;
    }

    /// <summary>The music makes room for the others, and comes back slowly.</summary>
    private int ReadMusic(Span<short> samples, double volume)
    {
        double wanted = 1;
        foreach (ISoundSource effect in _effects)
        {
            wanted = Math.Min(wanted, effect is AlarmSource ? UnderAlarm : UnderTone);
        }

        if (_music is not { } music)
        {
            _musicLevel = wanted;
            return 0;
        }

        int length = Fill(music, samples);
        if (length < samples.Length)
        {
            _music = null;
        }

        for (int i = 0; i < length; i++)
        {
            if (i % SoundFormat.Channels == 0 && _musicLevel != wanted)
            {
                _musicLevel = _musicLevel < wanted ? Math.Min(wanted, _musicLevel + _fadeStep) : Math.Max(wanted, _musicLevel - _fadeStep);
            }

            samples[i] = (short)(samples[i] * _musicLevel * volume);
        }

        return length;
    }
}
