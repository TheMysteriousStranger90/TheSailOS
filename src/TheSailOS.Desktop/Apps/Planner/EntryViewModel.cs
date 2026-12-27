using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Planning;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Planner;

/// <summary>Something that is on the chosen day.</summary>
public sealed partial class EntryViewModel(CalendarViewModel owner, CalendarEntry entry, AppTextSet texts)
{
    public string Text => entry.Text;

    public string Detail =>
        (entry.Time?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? texts.AllDay)
        + (entry.Repetition == Repetition.Never ? "" : $", {texts.RepetitionNames[(int)entry.Repetition]}");

    [RelayCommand]
    private Task DeleteAsync() => owner.DeleteAsync(entry);
}
