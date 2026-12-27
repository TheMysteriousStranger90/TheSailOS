using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Planning;

namespace TheSailOS.Desktop.Apps.Clock;

/// <summary>A day on which a new alarm should ring.</summary>
public sealed partial class DayToggleViewModel(ClockViewModel owner, int day) : ObservableObject
{
    public AlarmDays Day => (AlarmDays)(1 << day);

    public string Title => owner.L.Current.Apps.ShortDays[day];

    /// <summary>For tests.</summary>
    public string Id => $"on-{(DayOfWeek)day}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public void Refresh() => OnPropertyChanged(nameof(Title));

    [RelayCommand]
    private void Toggle() => IsSelected = !IsSelected;
}
