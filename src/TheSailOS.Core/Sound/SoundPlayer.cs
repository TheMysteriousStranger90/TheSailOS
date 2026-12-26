using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Sound;

/// <summary>Plays sounds with the volume of the system, which can be changed while something plays.</summary>
public sealed class SoundPlayer(ISoundOutput output, SystemSettings settings)
{
    private const string VolumeSetting = "sound.volume";
    private static readonly TimeSpan s_stopTimeout = TimeSpan.FromSeconds(2);

    private readonly Lock _lock = new();
    private volatile int _volume = settings[VolumeSetting];
    private VolumeSource? _playing;
    private volatile ISoundSource? _current;

    public bool IsAvailable => output.IsAvailable;

    public bool IsPlaying => output.IsPlaying;

    /// <summary>What is playing, so that a player notices when another sound has taken its place.</summary>
    public ISoundSource? Current => output.IsPlaying ? _current : null;

    /// <summary>From 0 to 100. The next start of the system uses it too.</summary>
    public int Volume
    {
        get => _volume;
        set
        {
            settings.Set(VolumeSetting, value);
            _volume = value;
        }
    }

    /// <summary>Plays a sound instead of the one that is playing.</summary>
    /// <returns>False if there is no sound card.</returns>
    public bool Play(ISoundSource source)
    {
        lock (_lock)
        {
            Stop();
            return Start(source);
        }
    }

    /// <summary>A short tone, unless something else is playing.</summary>
    public bool Beep(int frequency, int milliseconds)
    {
        lock (_lock)
        {
            return !output.IsPlaying && Start(new ToneSource(frequency, milliseconds));
        }
    }

    /// <summary>Rings for some seconds, also over music.</summary>
    public void Ring()
    {
        lock (_lock)
        {
            if (output.IsPlaying && _playing is { } playing)
            {
                playing.Mix(new AlarmSource(playing.SampleRate));
            }
            else
            {
                Start(new AlarmSource(SoundFormat.DefaultSampleRate));
            }
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            output.StopPlaying();
            long end = Environment.TickCount64 + (long)s_stopTimeout.TotalMilliseconds;
            while (output.IsPlaying && Environment.TickCount64 < end)
            {
                Thread.Sleep(5);
            }
        }
    }

    private bool Start(ISoundSource source)
    {
        var played = new VolumeSource(source, () => _volume);
        if (!output.TryStart(played))
        {
            return false;
        }

        _playing = played;
        _current = source;
        return true;
    }
}
