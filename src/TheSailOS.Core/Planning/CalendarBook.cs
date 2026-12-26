using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Planning;

/// <summary>The calendar of each user, in <c>~/.calendar</c>.</summary>
public sealed class CalendarBook(FileService files) : UserList<CalendarEntry>(files, ".calendar")
{
    /// <summary>What is on a day: first what has no time, then by the time.</summary>
    public static IReadOnlyList<CalendarEntry> GetDay(IEnumerable<CalendarEntry> entries, DateOnly day) =>
        [.. entries.Where(entry => entry.IsOn(day)).OrderBy(entry => entry.Time ?? TimeOnly.MinValue).ThenBy(entry => entry.Time is not null)];

    protected override IEnumerable<string> Format(CalendarEntry item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return
        [
            item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            item.Time?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "",
            item.Repetition.ToString(),
            OneLine(item.Text),
        ];
    }

    protected override CalendarEntry? Parse(string[] fields)
    {
        TimeOnly time = default;
        return fields is [var date, var clock, var repetition, var text]
            && DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day)
            && (clock.Length == 0 || TimeOnly.TryParseExact(clock, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
            && Enum.TryParse(repetition, out Repetition repeated) && Enum.IsDefined(repeated)
            ? new CalendarEntry(day, clock.Length == 0 ? null : time, text, repeated)
            : null;
    }
}
