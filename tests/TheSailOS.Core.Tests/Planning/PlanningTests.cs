using System.Globalization;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Services;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Planning;

public sealed class PlanningTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");
    private readonly ReminderService _reminders;

    public PlanningTests()
    {
        SystemRuntime runtime = _shell.Runtime;
        _reminders = new ReminderService(_shell.System, runtime.Sessions, runtime.Alarms, runtime.Calendar, runtime.Sound);
        runtime.Sessions.Add(Session, console: 1);
        _reminders.Start();
    }

    private ShellSession Session => _shell.Session!;

    public void Dispose() => _shell.Dispose();

    [Theory]
    [InlineData("2026-12-25", Repetition.Never, "2026-12-25", true)]
    [InlineData("2026-12-25", Repetition.Never, "2026-12-26", false)]
    [InlineData("2026-12-25", Repetition.Daily, "2026-12-24", false)]
    [InlineData("2026-12-25", Repetition.Weekly, "2027-01-01", true)]
    [InlineData("2026-01-31", Repetition.Monthly, "2026-02-28", true)]
    [InlineData("2026-01-31", Repetition.Monthly, "2026-03-28", false)]
    [InlineData("2024-02-29", Repetition.Yearly, "2027-02-28", true)]
    [InlineData("2024-02-29", Repetition.Yearly, "2028-02-28", false)]
    [InlineData("2024-02-29", Repetition.Yearly, "2027-03-28", false)]
    public void IsOn_Repetitions_FollowTheCalendar(string date, Repetition repetition, string day, bool expected) =>
        Assert.Equal(expected, new CalendarEntry(DateOnly.Parse(date, CultureInfo.InvariantCulture), null, "x", repetition).IsOn(DateOnly.Parse(day, CultureInfo.InvariantCulture)));

    [Fact]
    public void GetDays_AnyMonth_BeginsOnMonday()
    {
        IReadOnlyList<DateOnly> days = CalendarMonth.GetDays(new DateOnly(2026, 12, 15));

        Assert.Equal(42, days.Count);
        Assert.Equal(new DateOnly(2026, 11, 30), days[0]);
        Assert.Equal(DayOfWeek.Monday, days[0].DayOfWeek);
        Assert.Equal(new DateOnly(2027, 2, 1), CalendarMonth.GetDays(new DateOnly(2027, 2, 9))[0]);
    }

    [Fact]
    public void Calendar_SavedAndDamagedByHand_KeepsWhatMakesSense()
    {
        var entry = new CalendarEntry(new DateOnly(2026, 12, 31), new TimeOnly(23, 30), "Fire\tworks\n!", Repetition.Yearly);
        _shell.Runtime.Calendar.Change(Session, all => [.. all, entry]);
        _shell.Volume.WriteFile("/Home/anna/.calendar", _shell.Volume.ReadFile("/Home/anna/.calendar") + "nonsense\n2026-99-99\t\tNever\tx\n2026-12-30\t\tNever\tpack\n");

        IReadOnlyList<CalendarEntry> entries = _shell.Runtime.Calendar.Load(Session);

        Assert.Equal([entry with { Text = "Fire works !" }, new CalendarEntry(new DateOnly(2026, 12, 30), null, "pack", Repetition.Never)], entries);
    }

    /// <summary>The clock of the tests shows Friday, 25 December 2026, 12:00.</summary>
    [Fact]
    public void Check_AlarmIsDue_RingsOnceAndSwitchesItselfOff()
    {
        _shell.Execute("alarm 12:01 tea; alarm -w 12:01 work; alarm 11:59 late");
        Pass(TimeSpan.FromSeconds(59));
        Assert.Empty(Session.Messages);

        Pass(TimeSpan.FromSeconds(1));
        Pass(TimeSpan.FromSeconds(30));

        Assert.Equal(["12:01  tea", "12:01  work"], Session.Messages);
        Assert.Equal(1, _shell.Sound.Started);
        Assert.Equal([false, true, true], _shell.Runtime.Alarms.Load(Session).Select(alarm => alarm.IsOn));
    }

    [Fact]
    public void Check_WeekdaysAlarmOnSaturday_IsSilent()
    {
        _shell.Execute("alarm -w 12:01 work");
        _shell.Volume.Clock.Advance(TimeSpan.FromDays(1));
        _reminders.Start();

        Pass(TimeSpan.FromMinutes(2));

        Assert.Empty(Session.Messages);
    }

    [Fact]
    public void Check_AroundMidnight_BelongsToTheRightDay()
    {
        _shell.Execute("calendar -a 2026-12-25 23:59 last; calendar -a 2026-12-26 00:00 first; calendar -a 2026-12-26 23:59 tomorrow");
        _shell.Volume.Clock.Advance(TimeSpan.FromHours(11.9));
        _reminders.Start();
        _shell.Volume.Clock.Advance(TimeSpan.FromMinutes(4));
        _reminders.Start();

        Pass(TimeSpan.FromMinutes(4));

        Assert.Equal(["23:59  last", "00:00  first"], Session.Messages);
    }

    [Fact]
    public void Check_ClockWasSet_DoesNotRingForAllBetween()
    {
        _shell.Execute("alarm 14:00 tea");

        Pass(TimeSpan.FromHours(3));

        Assert.Empty(Session.Messages);
        Pass(TimeSpan.FromHours(-5));
        Assert.Empty(Session.Messages);
    }

    [Fact]
    public void Commands_ListAndRemove()
    {
        _shell.Execute("alarm -d 7:30 wake up; calendar -a 2026-12-31 party");
        _shell.Execute("alarm");
        Assert.Equal("  1  07:30  on   EveryDay    wake up\n", _shell.Output);
        _shell.Execute("cal");
        Assert.Contains(" 28  29  30  31*\n2026-12-31         party\n", _shell.Output, StringComparison.Ordinal);

        Assert.Equal(ExitCode.Failure, _shell.Execute("alarm -r 2"));
        Assert.Equal(ExitCode.Success, _shell.Execute("alarm -r 1"));
        Assert.Empty(_shell.Runtime.Alarms.Load(Session));
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("alarm 25:00"));
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("calendar -a 2026-12-31"));
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("calendar 2026"));
    }

    [Fact]
    public void Scores_OnlyTheBestStay()
    {
        HighScoreTable scores = _shell.Runtime.Scores;
        foreach (int points in new[] { 50, 10, 30, 20, 40 })
        {
            scores.Add(Session, "snake", points);
        }

        Assert.Null(scores.Add(Session, "snake", 5));
        Assert.Null(scores.Add(Session, "snake", 0));
        Assert.Equal(2, scores.Add(Session, "snake", 45));
        Assert.Equal(1, scores.Add(Session, "minesweeper-easy", 90));
        Assert.Equal(1, scores.Add(Session, "minesweeper-easy", 60));

        Assert.Equal([50, 45, 40, 30, 20], scores.GetBest(Session, "snake").Select(score => score.Points));
        Assert.Equal([60, 90], scores.GetBest(Session, "minesweeper-easy").Select(score => score.Points));
    }

    [Fact]
    public void Notes_CreateSaveDelete()
    {
        NoteBook notes = _shell.Runtime.Notes;
        Assert.Empty(notes.Load(Session));

        Note first = notes.Create(Session, "\n Shopping \nrope\n\ntar");
        Note second = notes.Create(Session, "");
        Assert.Equal(("Shopping", "rope tar"), (first.Title, first.Preview));
        Assert.Equal([second.Path, first.Path], notes.Load(Session).Select(note => note.Path));

        notes.Save(Session, second.Path, "Logbook");
        notes.Delete(Session, first.Path);

        Assert.Equal("Logbook", Assert.Single(notes.Load(Session)).Title);
        _shell.Execute("trash -l");
        Assert.Contains("/Home/anna/Notes/note-1.txt", _shell.Output, StringComparison.Ordinal);
    }

    private void Pass(TimeSpan time)
    {
        _shell.Volume.Clock.Advance(time);
        _reminders.Check();
    }
}
