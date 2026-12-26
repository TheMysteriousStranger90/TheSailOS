using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Apps.Planner;

/// <summary>A field of the month.</summary>
public sealed partial class DayViewModel(CalendarViewModel owner, DateOnly day, IReadOnlyList<string> texts) : ObservableObject
{
    private const int MaximumShown = 2;

    public DateOnly Day => day;

    /// <summary>For tests.</summary>
    public string Id => $"day-{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    public string Number => day.Day.ToString(CultureInfo.InvariantCulture);

    /// <summary>The first entries of the day.</summary>
    public IReadOnlyList<string> Texts { get; } = [.. texts.Take(MaximumShown)];

    /// <summary>How many more there are, or nothing.</summary>
    public string More => texts.Count > MaximumShown ? $"+{texts.Count - MaximumShown}" : "";

    public bool IsOther => day.Month != owner.Month.Month;

    public bool IsToday => day == owner.TodayDate;

    public bool IsSelected => day == owner.Selected;

    public void Refresh() => OnPropertyChanged(nameof(IsSelected));

    [RelayCommand]
    private void Select() => owner.Select(day);
}
