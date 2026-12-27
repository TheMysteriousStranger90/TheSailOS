namespace TheSailOS.Core.Planning;

/// <param name="Date">The first day.</param>
/// <param name="Time">When it begins, or <see langword="null"/> for the whole day. With a time it gives a reminder.</param>
/// <param name="Text">What it is.</param>
/// <param name="Repetition">When it comes again.</param>
public sealed record CalendarEntry(DateOnly Date, TimeOnly? Time, string Text, Repetition Repetition)
{
    public bool IsOn(DateOnly day) => day >= Date && Repetition switch
    {
        Repetition.Daily => true,
        Repetition.Weekly => day.DayOfWeek == Date.DayOfWeek,
        Repetition.Monthly => IsSameDay(day),
        Repetition.Yearly => day.Month == Date.Month && IsSameDay(day),
        _ => day == Date,
    };

    /// <summary>The 31st is the last day in a shorter month, and 29 February is the 28th in most years.</summary>
    private bool IsSameDay(DateOnly day) => day.Day == Math.Min(Date.Day, DateTime.DaysInMonth(day.Year, day.Month));
}
