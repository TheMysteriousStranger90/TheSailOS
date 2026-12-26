using System.Globalization;

namespace TheSailOS.Core.Scheduling;

/// <summary>
/// When a task runs: <c>every 10m</c>, <c>daily 07:30</c>, <c>at 2026-12-31 23:59</c> or <c>startup</c>.
/// All times are those of the time zone of the system.
/// </summary>
public sealed class TaskSchedule
{
    /// <summary>A shorter interval would keep the machine busy with starting the task.</summary>
    private static readonly TimeSpan s_minimumInterval = TimeSpan.FromSeconds(10);

    private readonly TimeSpan? _interval;
    private readonly TimeOnly? _timeOfDay;
    private readonly DateTime? _moment;

    private TaskSchedule(string text, TimeSpan? interval = null, TimeOnly? timeOfDay = null, DateTime? moment = null)
    {
        Text = text;
        _interval = interval;
        _timeOfDay = timeOfDay;
        _moment = moment;
    }

    /// <summary>The schedule as text that <see cref="Parse"/> understands.</summary>
    public string Text { get; }

    /// <summary>It runs once and is then removed.</summary>
    public bool IsOnce => _moment is not null;

    /// <exception cref="ArgumentException">The text is not a schedule.</exception>
    public static TaskSchedule Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (words)
        {
            case ["startup"]:
                return new TaskSchedule("startup");

            case ["every", var interval] when TimeText.TryParseDuration(interval, out TimeSpan duration):
                return duration >= s_minimumInterval
                    ? new TaskSchedule($"every {TimeText.Format(duration)}", interval: duration)
                    : throw new ArgumentException($"A task can run every {TimeText.Format(s_minimumInterval)} at most.");

            case ["daily", var time] when TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly timeOfDay):
                return new TaskSchedule($"daily {time}", timeOfDay: timeOfDay);

            case ["at", var date, var time] when DateTime.TryParseExact(
                $"{date} {time}", "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime moment):
                return new TaskSchedule($"at {date} {time}", moment: moment);

            default:
                throw new ArgumentException($"'{text}' is not a schedule. Use 'every 10m', 'daily 07:30', 'at 2026-12-31 23:59' or 'startup'.");
        }
    }

    /// <summary>The first run when the system starts or the task is created.</summary>
    /// <param name="now">The local time.</param>
    /// <param name="isStarting">The system has just started.</param>
    /// <returns><see langword="null"/> if there is none.</returns>
    public DateTimeOffset? GetFirst(DateTimeOffset now, bool isStarting) =>
        // A moment missed while the machine was off is made up for.
        _moment is { } moment ? new DateTimeOffset(moment, now.Offset)
        : _interval is null && _timeOfDay is null ? (isStarting ? now : null)
        : GetNext(now);

    /// <summary>The run after one at <paramref name="now"/>, a local time.</summary>
    public DateTimeOffset? GetNext(DateTimeOffset now)
    {
        if (_interval is { } interval)
        {
            return now + interval;
        }

        if (_timeOfDay is not { } timeOfDay)
        {
            return null;
        }

        var today = new DateTimeOffset(now.Date + timeOfDay.ToTimeSpan(), now.Offset);
        return today > now ? today : today.AddDays(1);
    }
}
