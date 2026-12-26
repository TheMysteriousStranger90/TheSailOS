namespace TheSailOS.Core.Planning;

/// <summary>A month as a calendar on the wall shows it.</summary>
public static class CalendarMonth
{
    private const int ShownDays = 6 * 7;

    /// <summary>Six weeks that begin on Monday, with the days of the neighbouring months around the wanted one.</summary>
    /// <param name="month">Any day of the month.</param>
    public static IReadOnlyList<DateOnly> GetDays(DateOnly month)
    {
        int first = new DateOnly(month.Year, month.Month, 1).DayNumber;
        int before = ((int)DateOnly.FromDayNumber(first).DayOfWeek + 6) % 7;
        return
        [
            .. Enumerable.Range(first - before, ShownDays)
                .Select(day => DateOnly.FromDayNumber(Math.Clamp(day, DateOnly.MinValue.DayNumber, DateOnly.MaxValue.DayNumber))),
        ];
    }
}
