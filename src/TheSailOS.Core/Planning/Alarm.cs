namespace TheSailOS.Core.Planning;

/// <param name="Time">When it rings.</param>
/// <param name="Days">On which days, Sunday first; none for only once.</param>
/// <param name="Text">What it is for. It may be empty.</param>
/// <param name="IsOn">Whether it rings at all.</param>
public sealed record Alarm(TimeOnly Time, AlarmDays Days, string Text, bool IsOn)
{
    public bool RingsOn(DateOnly day) => IsOn && (Days == AlarmDays.Once || Days.HasFlag((AlarmDays)(1 << (int)day.DayOfWeek)));
}
