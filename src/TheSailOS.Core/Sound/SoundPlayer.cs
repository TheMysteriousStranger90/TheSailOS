using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Sound;

/// <summary>Plays sounds with the volume of the system, which can be changed while something plays.</summary>
public sealed class SoundPlayer(ISoundOutput output, SystemSettings settings)
{
    private const string VolumeSetting = "sound.volume";
    private static readonly TimeSpan s_stopTimeout = TimeSpan.FromSeconds(2);

    private readonly Lock _lock = new();
    private volatile int _volume = settings[VolumeSetting];

    public bool IsAvailable => output.IsAvailable;

    public bool IsPlaying => output.IsPlaying;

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
            return output.TryStart(new VolumeSource(source, () => _volume));
        }
    }

    /// <summary>A short tone, unless something else is playing.</summary>
    public bool Beep(int frequency, int milliseconds)
    {
        lock (_lock)
        {
            return !output.IsPlaying && output.TryStart(new VolumeSource(new ToneSource(frequency, milliseconds), () => _volume));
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
}
