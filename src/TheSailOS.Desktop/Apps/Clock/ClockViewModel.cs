using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Scheduling;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Clock;

/// <summary>The time, alarms, timers and a stopwatch. Alarms and timers go on without this window.</summary>
public sealed partial class ClockViewModel : ObservableObject, IRefreshable
{
    private static readonly string[] s_timeFormats = ["HH:mm", "H:mm"];

    private readonly DesktopViewModel _desktop;
    private readonly AlarmBook _book;
    private readonly TimerTable _timers;
    private readonly TimeProvider _clock;
    private IReadOnlyList<Alarm> _alarms = [];
    private InterfaceLanguage _language;
    private int _revision;

    /// <summary>What the stopwatch had when it was stopped last, and since when it is running again.</summary>
    private TimeSpan _measured;
    private long? _startedAt;
    private TimeSpan _lastLap;

    public ClockViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        _book = desktop.Context.Runtime.Alarms;
        _timers = desktop.Context.Runtime.Timers;
        _clock = desktop.Context.Runtime.Clock;
        _language = L.Language;
        NewDays = [.. Enumerable.Range(1, 7).Select(day => new DayToggleViewModel(this, day % 7))];
        Refresh();
        _ = LoadAsync();
    }

    public Localizer L => _desktop.L;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsClock), nameof(ShowsAlarms), nameof(ShowsTimers), nameof(ShowsStopwatch))]
    public partial ClockTab Tab { get; private set; }

    public bool ShowsClock => Tab == ClockTab.Clock;

    public bool ShowsAlarms => Tab == ClockTab.Alarms;

    public bool ShowsTimers => Tab == ClockTab.Timers;

    public bool ShowsStopwatch => Tab == ClockTab.Stopwatch;

    /// <summary>For the clock with hands.</summary>
    [ObservableProperty]
    public partial TimeSpan Time { get; private set; }

    [ObservableProperty]
    public partial string TimeText { get; private set; } = "";

    [ObservableProperty]
    public partial string DateText { get; private set; } = "";

    /// <summary>The next alarm, or nothing.</summary>
    [ObservableProperty]
    public partial string NextAlarmText { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoAlarms))]
    public partial IReadOnlyList<AlarmViewModel> Alarms { get; private set; } = [];

    public bool HasNoAlarms => Alarms.Count == 0;

    [ObservableProperty]
    public partial string NewAlarmTime { get; set; } = "";

    [ObservableProperty]
    public partial string NewAlarmText { get; set; } = "";

    public IReadOnlyList<DayToggleViewModel> NewDays { get; }

    public ObservableCollection<TimerViewModel> Timers { get; } = [];

    public bool HasNoTimers => Timers.Count == 0;

    /// <summary>In minutes.</summary>
    public IReadOnlyList<int> TimerChoices { get; } = [1, 3, 5, 10, 15, 20, 30, 60];

    [ObservableProperty]
    public partial string NewTimerText { get; set; } = "";

    [ObservableProperty]
    public partial string? Message { get; private set; }

    public bool IsMeasuring => _startedAt is not null;

    public string StopwatchText => Format(Measured, hasTenths: true);

    public string StartText => IsMeasuring ? L.Current.Apps.StopWatch : L.Current.Apps.StartWatch;

    public string LapText => IsMeasuring ? L.Current.Apps.LapWatch : L.Current.Apps.ResetWatch;

    public ObservableCollection<LapViewModel> Laps { get; } = [];

    private TimeSpan Measured => _measured + (_startedAt is { } start ? _clock.GetElapsedTime(start) : TimeSpan.Zero);

    /// <summary>Hours only if there are some.</summary>
    internal static string Format(TimeSpan time, bool hasTenths)
    {
        time = time < TimeSpan.Zero ? TimeSpan.Zero : time;
        string text = time.TotalHours >= 1
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{time.Minutes:00}:{time.Seconds:00}");
        return hasTenths ? string.Create(CultureInfo.InvariantCulture, $"{text}.{time.Milliseconds / 100}") : text;
    }

    /// <summary>Called twice a second.</summary>
    public void Refresh()
    {
        DateTimeOffset now = _clock.GetLocalNow();
        Time = new TimeSpan(now.Hour, now.Minute, now.Second);
        TimeText = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        DateText = L.Current.FormatDate(now);
        if (_language != L.Language)
        {
            _language = L.Language;
            OnPropertyChanged(string.Empty);
            foreach (DayToggleViewModel day in NewDays)
            {
                day.Refresh();
            }

            ShowAlarms();
        }

        NextAlarmText = FindNextAlarm(now.DateTime);
        RefreshTimers();
        RefreshStopwatch();
        if (_revision != _book.Revision)
        {
            _ = LoadAsync();
        }
    }

    /// <summary>Called more often by the view while the stopwatch is running.</summary>
    public void RefreshStopwatch() => OnPropertyChanged(nameof(StopwatchText));

    [RelayCommand]
    public void ShowTab(ClockTab tab) => Tab = tab;

    [RelayCommand]
    public async Task AddAlarmAsync()
    {
        if (!TimeOnly.TryParseExact(NewAlarmTime.Trim(), s_timeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly time))
        {
            Message = L.Current.Apps.WrongTime;
            return;
        }

        AlarmDays days = NewDays.Where(day => day.IsSelected).Aggregate(AlarmDays.Once, static (all, day) => all | day.Day);
        var added = new Alarm(time, days, NewAlarmText.Trim(), IsOn: true);
        if (await RunAsync(() => _book.Change(_desktop.Session, alarms => alarms.Append(added).OrderBy(alarm => alarm.Time))))
        {
            NewAlarmTime = NewAlarmText = "";
            foreach (DayToggleViewModel day in NewDays)
            {
                day.IsSelected = false;
            }

            _desktop.Context.Host.Log("clock alarm set");
        }
    }

    [RelayCommand]
    public void AddTimer(int minutes)
    {
        try
        {
            string text = NewTimerText.Trim();
            _timers.Add(_desktop.Session.UserName, TimeSpan.FromMinutes(minutes), text.Length > 0 ? text : TextSet.Format(L.Current.Apps.MinutesShort, minutes));
            NewTimerText = "";
            Message = null;
            RefreshTimers();
        }
        catch (ArgumentException exception)
        {
            Message = exception.Message;
        }
    }

    [RelayCommand]
    public void StartOrStop()
    {
        if (_startedAt is null)
        {
            _startedAt = _clock.GetTimestamp();
        }
        else
        {
            _measured = Measured;
            _startedAt = null;
        }

        ShowStopwatchState();
    }

    /// <summary>Notes a lap while it is running, and goes back to 0 when it is not.</summary>
    [RelayCommand]
    public void LapOrReset()
    {
        if (IsMeasuring)
        {
            TimeSpan total = Measured;
            Laps.Insert(0, new LapViewModel(TextSet.Format(L.Current.Apps.LapNumber, Laps.Count + 1), Format(total - _lastLap, true), Format(total, true)));
            _lastLap = total;
        }
        else
        {
            _measured = _lastLap = TimeSpan.Zero;
            Laps.Clear();
        }

        ShowStopwatchState();
    }

    internal TimeSpan GetRemaining(UserTimer timer) => timer.Due - _timers.Now;

    internal void RemoveTimer(UserTimer timer)
    {
        try
        {
            _timers.Remove(timer.Id, _desktop.Session.UserName);
        }
        catch (ArgumentException)
        {
            // It has just rung.
        }

        RefreshTimers();
    }

    /// <param name="number">The place of the alarm.</param>
    /// <param name="alarm">What takes its place, or <see langword="null"/> to delete it.</param>
    internal Task ChangeAlarmAsync(int number, Alarm? alarm) => RunAsync(() => _book.Change(
        _desktop.Session, alarms => alarms.Index().Select(pair => pair.Index == number ? alarm : pair.Item).OfType<Alarm>()));

    private void ShowStopwatchState()
    {
        OnPropertyChanged(nameof(IsMeasuring));
        OnPropertyChanged(nameof(StartText));
        OnPropertyChanged(nameof(LapText));
        OnPropertyChanged(nameof(StopwatchText));
    }

    private void RefreshTimers()
    {
        UserTimer[] timers = [.. _timers.GetTimers(_desktop.Session.UserName).OrderBy(timer => timer.Due)];
        if (!timers.Select(timer => timer.Id).SequenceEqual(Timers.Select(timer => timer.Id)))
        {
            Timers.Clear();
            foreach (UserTimer timer in timers)
            {
                Timers.Add(new TimerViewModel(this, timer));
            }

            OnPropertyChanged(nameof(HasNoTimers));
        }

        foreach (TimerViewModel timer in Timers)
        {
            timer.Refresh();
        }
    }

    private string FindNextAlarm(DateTime now)
    {
        (DateTime Moment, Alarm Alarm)[] coming =
        [
            .. _alarms.SelectMany(alarm => Enumerable.Range(0, 8)
                .Select(day => (Day: DateOnly.FromDateTime(now).AddDays(day), Alarm: alarm))
                .Where(pair => alarm.RingsOn(pair.Day))
                .Select(pair => (pair.Day.ToDateTime(alarm.Time), alarm))
                .Where(pair => pair.Item1 > now).Take(1)),
        ];
        if (coming.Length == 0)
        {
            return "";
        }

        DateTime next = coming.Min(pair => pair.Moment);
        return TextSet.Format(L.Current.Apps.NextAlarm, L.Current.Apps.ShortDays[(int)next.DayOfWeek], next.ToString("HH:mm", CultureInfo.InvariantCulture));
    }

    private Task<bool> LoadAsync() => RunAsync(() => _book.Load(_desktop.Session));

    private async Task<bool> RunAsync(Func<IReadOnlyList<Alarm>> work)
    {
        try
        {
            _revision = _book.Revision;
            _alarms = await _desktop.Context.RunAsync("clock", work);
            _revision = _book.Revision;
            Message = null;
            ShowAlarms();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Message = exception.Message;
            ShowAlarms();
            return false;
        }
    }

    private void ShowAlarms()
    {
        Alarms = [.. _alarms.Select((alarm, number) => new AlarmViewModel(this, alarm, number, L.Current.Apps))];
        NextAlarmText = FindNextAlarm(_clock.GetLocalNow().DateTime);
    }
}
