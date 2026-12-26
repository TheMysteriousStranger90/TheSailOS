using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Time;

/// <summary>
/// The clock of the system: the hardware clock with a correction, and the time zone from the settings. The kernel
/// cannot set the hardware clock and knows no time zones, so both are numbers in <see cref="SystemSettings"/>.
/// </summary>
public sealed class SystemClock(TimeProvider hardware, SystemSettings settings) : TimeProvider
{
    /// <summary>All settings of the clock begin with it.</summary>
    public const string SettingPrefix = "time.";

    /// <summary>What the hardware clock is wrong by.</summary>
    public const string CorrectionSetting = "time.correction-seconds";

    /// <summary>.NET knows no zones further away.</summary>
    private static readonly TimeSpan s_maximumOffset = TimeSpan.FromHours(14);

    private TimeZoneInfo _zone = TimeZoneInfo.Utc;

    public override long TimestampFrequency => hardware.TimestampFrequency;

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
            TimeSpan offset = TimeSpan.FromMinutes(settings["time.zone-minutes"]) + TimeSpan.FromHours(settings["time.summer"]);
            return offset < s_maximumOffset ? offset : s_maximumOffset;
        }
    }

    public override DateTimeOffset GetUtcNow() => hardware.GetUtcNow().AddSeconds(settings[CorrectionSetting]);

    public override long GetTimestamp() => hardware.GetTimestamp();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        hardware.CreateTimer(callback, state, dueTime, period);

    /// <summary>Moves the clock, forward if <paramref name="difference"/> is positive.</summary>
    /// <exception cref="ArgumentException">The time is too far from the one of the hardware clock.</exception>
    public void Correct(TimeSpan difference) => SetCorrection(Math.Round(settings[CorrectionSetting] + difference.TotalSeconds));

    /// <summary>Makes the clock show a time from now on.</summary>
    /// <param name="local">The right time in the time zone of the system.</param>
    /// <exception cref="ArgumentException">The time is too far from the one of the hardware clock.</exception>
    public void Set(DateTime local)
    {
        var wanted = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Offset);
        SetCorrection(Math.Round((wanted - hardware.GetUtcNow()).TotalSeconds));
    }

    private void SetCorrection(double correction) =>
        settings.Set(CorrectionSetting, Math.Abs(correction) <= SystemSettings.MaximumClockCorrection
            ? (int)correction
            : throw new ArgumentException("This time is too far away from the one of the hardware clock."));
}
