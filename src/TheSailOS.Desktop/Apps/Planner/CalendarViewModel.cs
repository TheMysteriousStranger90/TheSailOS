using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Planner;

/// <summary>A month with what is planned, and the chosen day beside it.</summary>
public sealed partial class CalendarViewModel : ObservableObject, IRefreshable
{
    private static readonly string[] s_timeFormats = ["HH:mm", "H:mm"];

    private readonly DesktopViewModel _desktop;
    private readonly CalendarBook _book;
    private IReadOnlyList<CalendarEntry> _entries = [];
    private InterfaceLanguage _language;
    private int _revision;

    public CalendarViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        _book = desktop.Context.Runtime.Calendar;
        _language = L.Language;
        TodayDate = Month = Selected = GetToday();
        Show();
        _ = LoadAsync();
    }

    public Localizer L => _desktop.L;

    public DateOnly TodayDate { get; private set; }

    /// <summary>Any day of the month that is shown.</summary>
    public DateOnly Month { get; private set; }

    public DateOnly Selected { get; private set; }

    public string MonthText => $"{Texts.MonthNames[Month.Month - 1]} {Month.Year.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Monday first.</summary>
    public IReadOnlyList<string> WeekDays => [.. Enumerable.Range(1, 7).Select(day => Texts.ShortDays[day % 7])];

    public string SelectedText => Capitalize(L.Current.FormatDate(new DateTimeOffset(Selected.ToDateTime(default), TimeSpan.Zero)));

    [ObservableProperty]
    public partial IReadOnlyList<DayViewModel> Days { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<EntryViewModel> Entries { get; private set; } = [];

    public bool IsEmpty => Entries.Count == 0;

    [ObservableProperty]
    public partial string NewText { get; set; } = "";

    [ObservableProperty]
    public partial string NewTime { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RepetitionText))]
    public partial Repetition NewRepetition { get; private set; }

    public string RepetitionText => Texts.RepetitionNames[(int)NewRepetition];

    [ObservableProperty]
    public partial string? Message { get; private set; }

    private AppTextSet Texts => L.Current.Apps;

    /// <summary>At midnight another day is today, and another program may have changed the calendar.</summary>
    public void Refresh()
    {
        DateOnly today = GetToday();
        if (today != TodayDate || _language != L.Language)
        {
            TodayDate = today;
            _language = L.Language;
            OnPropertyChanged(string.Empty);
            Show();
        }

        if (_revision != _book.Revision)
        {
            _ = LoadAsync();
        }
    }

    public void Select(DateOnly day)
    {
        bool isOther = (day.Year, day.Month) != (Month.Year, Month.Month);
        Selected = day;
        Month = day;
        if (isOther)
        {
            Show();
        }
        else
        {
            foreach (DayViewModel shown in Days)
            {
                shown.Refresh();
            }

            ShowDay();
        }
    }

    /// <summary>The arrow keys.</summary>
    public void Move(int days)
    {
        if (Selected.DayNumber + days is >= 0 and var number && number <= DateOnly.MaxValue.DayNumber)
        {
            Select(DateOnly.FromDayNumber(number));
        }
    }

    [RelayCommand]
    public void ShowMonth(string step)
    {
        int months = int.Parse(step, CultureInfo.InvariantCulture);
        if (Month.Year is > 1 and < 9999)
        {
            Select(Selected.AddMonths(months));
        }
    }

    [RelayCommand]
    public void ShowToday() => Select(TodayDate);

    [RelayCommand]
    public void ChangeRepetition() => NewRepetition = (Repetition)(((int)NewRepetition + 1) % Texts.RepetitionNames.Count);

    [RelayCommand]
    public async Task AddAsync()
    {
        TimeOnly time = default;
        string clock = NewTime.Trim();
        if (NewText.Trim().Length == 0)
        {
            return;
        }

        if (clock.Length > 0 && !TimeOnly.TryParseExact(clock, s_timeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
        {
            Message = Texts.WrongTime;
            return;
        }

        var added = new CalendarEntry(Selected, clock.Length == 0 ? null : time, NewText.Trim(), NewRepetition);
        if (await ChangeAsync(entries => [.. entries, added]))
        {
            NewText = "";
            NewTime = "";
            NewRepetition = Repetition.Never;
        }
    }

    internal Task DeleteAsync(CalendarEntry entry) => ChangeAsync(entries =>
    {
        // Two that are the same stay apart.
        List<CalendarEntry> rest = [.. entries];
        rest.Remove(entry);
        return rest;
    });

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private DateOnly GetToday() => DateOnly.FromDateTime(_desktop.Context.Runtime.Clock.GetLocalNow().DateTime);

    private Task<bool> LoadAsync() => RunAsync(() => _book.Load(_desktop.Session));

    private async Task<bool> ChangeAsync(Func<IReadOnlyList<CalendarEntry>, IEnumerable<CalendarEntry>> change)
    {
        bool isDone = await RunAsync(() => _book.Change(_desktop.Session, change));
        _desktop.Context.Host.Log(isDone ? "calendar changed" : "calendar failed");
        return isDone;
    }

    private async Task<bool> RunAsync(Func<IReadOnlyList<CalendarEntry>> work)
    {
        try
        {
            _revision = _book.Revision;
            _entries = await _desktop.Context.RunAsync("calendar", work);
            _revision = _book.Revision;
            Message = null;
            Show();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Message = exception.Message;
            return false;
        }
    }

    private void Show()
    {
        Days = [.. CalendarMonth.GetDays(Month).Select(day => new DayViewModel(this, day, [.. CalendarBook.GetDay(_entries, day).Select(entry => entry.Text)]))];
        OnPropertyChanged(nameof(MonthText));
        ShowDay();
    }

    private void ShowDay()
    {
        Entries = [.. CalendarBook.GetDay(_entries, Selected).Select(entry => new EntryViewModel(this, entry, Texts))];
        OnPropertyChanged(nameof(SelectedText));
    }
}
