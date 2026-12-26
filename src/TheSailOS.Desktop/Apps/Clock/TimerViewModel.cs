using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Scheduling;

namespace TheSailOS.Desktop.Apps.Clock;

/// <summary>A timer that is running.</summary>
public sealed partial class TimerViewModel(ClockViewModel owner, UserTimer timer) : ObservableObject
{
    public int Id => timer.Id;

    public string Text => timer.Text;

    public string Remaining => ClockViewModel.Format(owner.GetRemaining(timer), hasTenths: false);

    public void Refresh() => OnPropertyChanged(nameof(Remaining));

    [RelayCommand]
    private void Delete() => owner.RemoveTimer(timer);
}
