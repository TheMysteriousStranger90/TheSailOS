using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Planning;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Clock;

/// <summary>A line in the list of alarms.</summary>
/// <param name="owner">The clock.</param>
/// <param name="alarm">The alarm.</param>
/// <param name="number">Its place in the list from 0; two alarms may be the same.</param>
/// <param name="texts">The language.</param>
public sealed partial class AlarmViewModel(ClockViewModel owner, Alarm alarm, int number, AppTextSet texts)
{
    public string Time => alarm.Time.ToString("HH:mm", CultureInfo.InvariantCulture);

    public string Detail => alarm.Text.Length > 0 ? $"{alarm.Text}, {Describe(alarm.Days, texts)}" : Describe(alarm.Days, texts);

    /// <summary>For tests.</summary>
    public string Id => $"alarm-{number}";

    public bool IsOn
    {
        get => alarm.IsOn;
        set => _ = value == alarm.IsOn ? Task.CompletedTask : owner.ChangeAlarmAsync(number, alarm with { IsOn = value });
    }

    internal static string Describe(AlarmDays days, AppTextSet texts) => days switch
    {
        AlarmDays.Once => texts.OnlyOnce,
        AlarmDays.EveryDay => texts.EveryDay,
        AlarmDays.Weekdays => texts.OnWeekdays,
        _ => string.Join(' ', Enumerable.Range(1, 7).Select(day => day % 7).Where(day => days.HasFlag((AlarmDays)(1 << day))).Select(day => texts.ShortDays[day])),
    };

    [RelayCommand]
    private Task DeleteAsync() => owner.ChangeAlarmAsync(number, null);
}
