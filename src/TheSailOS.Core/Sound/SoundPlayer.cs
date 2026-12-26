using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Sound;

/// <summary>
/// Plays music and over it the short sounds of the system, with the volume of the system, which can be changed while
/// something plays.
/// </summary>
public sealed class SoundPlayer
{
    private const string VolumeSetting = "sound.volume";
    private const string EffectsSetting = "sound.effects-volume";
    private const string CardSetting = "sound.card";
    private static readonly TimeSpan s_stopTimeout = TimeSpan.FromSeconds(2);

    private readonly ISoundOutput _output;
    private readonly SystemSettings _settings;
    private readonly ProcessTable _processes;
    private readonly Lock _lock = new();
    private volatile int _volume;
    private volatile int _effectsVolume;
    private volatile SoundMixer? _mixer;

    public SoundPlayer(ISoundOutput output, SystemSettings settings, ProcessTable processes)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(settings);

        _output = output;
        _settings = settings;
        _processes = processes;
        _volume = settings[VolumeSetting];
        _effectsVolume = settings[EffectsSetting];
        settings.Changed += OnSettingChanged;
    }

    public bool IsAvailable => _output.Cards.Count > 0;

    /// <summary>Whether the card has something to play, also if it is only a short tone.</summary>
    public bool IsPlaying => _output.IsPlaying;

    /// <summary>Where the sound cards are.</summary>
    public IReadOnlyList<string> Cards => _output.Cards;

    /// <summary>The number of the card that plays. The first one replaces a card that is not there any more.</summary>
    public int Card => _settings[CardSetting] is var card && card < _output.Cards.Count ? card : 0;

    /// <summary>The music that is playing, so that a player notices when another one has taken its place.</summary>
    public ISoundSource? Current => _output.IsPlaying ? _mixer?.Music : null;

    /// <summary>From 0 to 100. The next start of the system uses it too.</summary>
    public int Volume
    {
        get => _volume;
        set
        {
            _settings.Set(VolumeSetting, value);
            _volume = value;
        }
    }

    /// <summary>How loud notifications and reminders are compared with everything else, from 0 to 100.</summary>
    public int EffectsVolume
    {
        get => _effectsVolume;
        set
        {
            _settings.Set(EffectsSetting, value);
            _effectsVolume = value;
        }
    }

    /// <summary>Opens a WAV file. A large one is read while it plays.</summary>
    /// <exception cref="InvalidDataException">This is not a WAV file that can be played.</exception>
    public WaveSource Open(FileService files, Identity identity, SailPath path)
    {
        ArgumentNullException.ThrowIfNull(files);
        return WaveSource.Open(SoundFile.Open(files.OpenReader(identity, path), _processes));
    }

    /// <summary>Plays music instead of the one that is playing. Short sounds go on over it.</summary>
    /// <returns>False if there is no sound card.</returns>
    public bool Play(ISoundSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (_lock)
        {
            return Use(source.SampleRate, mixer => mixer.SampleRate == source.SampleRate && mixer.TryPlay(source));
        }
    }

    /// <summary>A short tone, also over music.</summary>
    /// <returns>False if there is no sound card.</returns>
    public bool Beep(int frequency, int milliseconds) => AddEffect(rate => new ToneSource(frequency, milliseconds, rate));

    /// <summary>Rings for some seconds, also over music.</summary>
    public void Ring() => AddEffect(static rate => new AlarmSource(rate));

    /// <summary>Ends everything.</summary>
    public void Stop()
    {
        lock (_lock)
        {
            StopCard();
        }
    }

    /// <summary>Ends this music, if it is still playing. A tone that sounds over it goes on.</summary>
    public void Stop(ISoundSource source) => _mixer?.Remove(source);

    private bool AddEffect(Func<int, ISoundSource> create)
    {
        lock (_lock)
        {
            return Use(SoundFormat.DefaultSampleRate, mixer => mixer.TryAdd(create(mixer.SampleRate)));
        }
    }

    /// <summary>Gives a sound to the mixer that is playing, or starts another one if it cannot take it.</summary>
    private bool Use(int sampleRate, Func<SoundMixer, bool> tryGive)
    {
        if (_output.IsPlaying && _mixer is { } playing && tryGive(playing))
        {
            return true;
        }

        StopCard();
        var mixer = new SoundMixer(sampleRate, () => _volume, () => _effectsVolume);
        tryGive(mixer);
        try
        {
            if (_output.TryStart(mixer, Card, work => _processes.Start("sound", Identity.SystemName, ProcessKind.Service, _ => work())))
            {
                _mixer = mixer;
                return true;
            }
        }
        catch (InvalidOperationException)
        {
            // There is no memory for another thread. The system is more important than its sounds.
        }

        return false;
    }

    private void StopCard()
    {
        _output.StopPlaying();
        long end = Environment.TickCount64 + (long)s_stopTimeout.TotalMilliseconds;
        while (_output.IsPlaying && Environment.TickCount64 < end)
        {
            Thread.Sleep(5);
        }
    }

    private void OnSettingChanged(string name)
    {
        switch (name)
        {
            case VolumeSetting:
                _volume = _settings[VolumeSetting];
                break;
            case EffectsSetting:
                _effectsVolume = _settings[EffectsSetting];
                break;
            case CardSetting:
                // The music goes on where it was, out of other loudspeakers.
                lock (_lock)
                {
                    ISoundSource? music = Current;
                    StopCard();
                    if (music is not null)
                    {
                        Use(music.SampleRate, mixer => mixer.TryPlay(music));
                    }
                }

                break;
        }
    }
}
