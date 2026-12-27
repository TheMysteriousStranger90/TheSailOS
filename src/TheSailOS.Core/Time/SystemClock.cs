using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Time;

/// <summary>
/// The clock of the system: the hardware clock with a correction, and the time zone from the settings. The kernel
/// cannot set the hardware clock and knows no time zones, so both are numbers in <see cref="SystemSettings"/>.
/// </summary>
public sealed class SystemClock : TimeProvider
{
    /// <summary>All settings of the clock begin with it.</summary>
    public const string SettingPrefix = "time.";

    /// <summary>What the hardware clock is wrong by.</summary>
    public const string CorrectionSetting = "time.correction-seconds";

    /// <summary>Whether <see cref="FollowHardwareClock"/> chooses the time zone.</summary>
    public const string AutomaticZoneSetting = "time.zone-automatic";

    private const string ZoneSetting = "time.zone-minutes";
    private const string SummerSetting = "time.summer";

    /// <summary>All zones differ by a multiple of it.</summary>
    private const int ZoneStep = 15;

    /// <summary>How wrong a hardware clock may be that nobody has set for a while, in seconds.</summary>
    private const int LargestMistake = 120;

    /// <summary>.NET knows no zones further away.</summary>
    private static readonly TimeSpan s_maximumOffset = TimeSpan.FromHours(14);

    private readonly TimeProvider _hardware;
    private readonly SystemSettings _settings;
    private TimeZoneInfo _zone = TimeZoneInfo.Utc;
    private bool _isFollowing;

    public SystemClock(TimeProvider hardware, SystemSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _hardware = hardware;
        _settings = settings;
        settings.Changed += name =>
        {
            // Whoever chooses a zone means it.
            if (name is ZoneSetting or SummerSetting && !_isFollowing && settings[AutomaticZoneSetting] == 1)
            {
                settings.Set(AutomaticZoneSetting, 0);
            }
        };
    }

    public override long TimestampFrequency => _hardware.TimestampFrequency;

    public override TimeZoneInfo LocalTimeZone
    {
        get
        {
            TimeSpan offset = Offset;
            if (_zone.BaseUtcOffset != offset)
            {
                _zone = TimeZoneInfo.CreateCustomTimeZone("Local", offset, "Local", "Local");
            }

            return _zone;
        }
    }

    /// <summary>The difference to UTC, summer time included.</summary>
    public TimeSpan Offset
    {
        get
        {
            TimeSpan offset = TimeSpan.FromMinutes(_settings[ZoneSetting]) + TimeSpan.FromHours(_settings[SummerSetting]);
            return offset < s_maximumOffset ? offset : s_maximumOffset;
        }
    }

    public override DateTimeOffset GetUtcNow() => _hardware.GetUtcNow().AddSeconds(_settings[CorrectionSetting]);

    public override long GetTimestamp() => _hardware.GetTimestamp();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        _hardware.CreateTimer(callback, state, dueTime, period);

    /// <summary>Moves the clock, forward if <paramref name="difference"/> is positive.</summary>
    /// <exception cref="ArgumentException">The time is too far from the one of the hardware clock.</exception>
    public void Correct(TimeSpan difference) => SetCorrection(Math.Round(_settings[CorrectionSetting] + difference.TotalSeconds));

    /// <summary>
    /// Finds out the time zone. The kernel cannot ask anybody for it, but the clock of a virtual machine in VMware and that
    /// of a computer with Windows show the local time: what it differs by from the right one is the time zone, with summer
    /// time. A clock that runs on UTC says nothing. Call it when the clock has just been compared with a time server.
    /// </summary>
    /// <returns>Whether the time zone has changed.</returns>
    public bool FollowHardwareClock()
    {
        int ahead = -_settings[CorrectionSetting];
        int minutes = (int)Math.Round(ahead / 60.0 / ZoneStep) * ZoneStep;
        var offset = TimeSpan.FromMinutes(minutes);
        if (_settings[AutomaticZoneSetting] == 0 || minutes == 0 || offset == Offset || Math.Abs(ahead - (minutes * 60)) > LargestMistake
            || SystemSettings.Definitions.First(static definition => definition.Name == ZoneSetting) is var zone && (minutes < zone.Minimum || minutes > zone.Maximum))
        {
            return false;
        }

        _isFollowing = true;
        try
        {
            _settings.Set(ZoneSetting, minutes);
            _settings.Set(SummerSetting, 0);
        }
        finally
        {
            _isFollowing = false;
        }

        return true;
    }

    /// <summary>Makes the clock show a time from now on.</summary>
    /// <param name="local">The right time in the time zone of the system.</param>
    /// <exception cref="ArgumentException">The time is too far from the one of the hardware clock.</exception>
    public void Set(DateTime local)
    {
        var wanted = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Offset);
        SetCorrection(Math.Round((wanted - _hardware.GetUtcNow()).TotalSeconds));
    }

    private void SetCorrection(double correction) =>
        _settings.Set(CorrectionSetting, Math.Abs(correction) <= SystemSettings.MaximumClockCorrection
            ? (int)correction
            : throw new ArgumentException("This time is too far away from the one of the hardware clock."));
}
