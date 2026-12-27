namespace TheSailOS.Core.Planning;

/// <summary>Days of the week, in the order of <see cref="DayOfWeek"/>.</summary>
[Flags]
public enum AlarmDays
{
    Once = 0,
    Sunday = 1,
    Monday = 2,
    Tuesday = 4,
    Wednesday = 8,
    Thursday = 16,
    Friday = 32,
    Saturday = 64,
    Weekdays = Monday | Tuesday | Wednesday | Thursday | Friday,
    EveryDay = Weekdays | Saturday | Sunday,
}
