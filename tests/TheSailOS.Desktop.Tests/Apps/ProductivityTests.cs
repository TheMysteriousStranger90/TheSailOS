using TheSailOS.Core.Applications.Sheets;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps.Clock;
using TheSailOS.Desktop.Apps.Notes;
using TheSailOS.Desktop.Apps.Planner;
using TheSailOS.Desktop.Apps.Player;
using TheSailOS.Desktop.Apps.Sheets;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Tests.Apps;

public sealed class ProductivityTests : IDisposable
{
    private readonly LoggedInDesktop _anna = new("anna", TemporarySystem.AnnaPassword);

    public void Dispose() => _anna.Dispose();

    [Fact]
    public void Sheet_TypedPointedAndSaved_ComesBack()
    {
        SheetViewModel sheet = _anna.Open<SheetViewModel>("sheets");
        Type(sheet, "10");
        Type(sheet, "20");

        // The formula is written with clicks on the cells.
        sheet.BeginEdit("=");
        Assert.True(sheet.TryPointAt(new CellAddress(0, 0)));
        Assert.False(sheet.TryPointAt(new CellAddress(0, 1)));
        sheet.EditText += "+SUM(";
        Assert.True(sheet.TryPointAt(new CellAddress(0, 0)));
        Assert.True(sheet.TryPointTo(new CellAddress(0, 1)));
        sheet.EndPointing();
        Assert.Equal("=A1+SUM(A1:A2", sheet.EditText);
        sheet.EditText += ")";
        sheet.Commit();
        Assert.Equal("40", sheet.Sheet.GetValue(new CellAddress(0, 2)).Text);
        Assert.Equal("Untitled •", sheet.WindowTitle);

        sheet.PathText = "~/Documents/cargo";
        sheet.SaveCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => sheet.WindowTitle == "cargo.csv");
        Assert.Equal("10\n20\n=A1+SUM(A1:A2)\n", _anna.Test.Volume.ReadFile("/Home/anna/Documents/cargo.csv"));

        SheetViewModel other = _anna.Open<SheetViewModel>("sheets");
        other.Open(_anna.Desktop.Session.Resolve("~/Documents/cargo.csv"));
        LoggedInDesktop.WaitUntil(() => other.Sheet.GetValue(new CellAddress(0, 2)).Text == "40");
    }

    [Fact]
    public void Sheet_CopyAndPaste_KeepsFormulasOnlyFromHere()
    {
        SheetViewModel sheet = _anna.Open<SheetViewModel>("sheets");
        Type(sheet, "5");
        Type(sheet, "=A1*2");
        sheet.GoTo(new CellAddress(0, 0));
        sheet.GoTo(new CellAddress(0, 1), extends: true);
        Assert.Equal("Sum 15, average 7.5, numbers: 2", sheet.StatusText);

        string copied = sheet.Copy();
        Assert.Equal("5\n10\n", copied);
        sheet.GoTo(new CellAddress(2, 3));
        sheet.Paste(copied);
        Assert.Equal("=C4*2", sheet.Sheet.GetText(new CellAddress(2, 4)));

        sheet.GoTo(new CellAddress(5, 0));
        sheet.Paste("a\tb\nc\td");
        Assert.Equal("d", sheet.Sheet.GetText(new CellAddress(6, 1)));
        sheet.Undo();
        sheet.Undo();
        Assert.Equal(2, sheet.Sheet.UsedCells.Count);
    }

    [Fact]
    public void Sheet_MovedOverTheEdge_StaysInside()
    {
        SheetViewModel sheet = _anna.Open<SheetViewModel>("sheets");

        sheet.Move(-5, -5);
        Assert.Equal("A1", sheet.CursorText);
        sheet.Jump(1, 0);
        sheet.Jump(0, 1);
        Assert.Equal("AZ999", sheet.CursorText);
        sheet.Move(1, 1);
        Assert.Equal("AZ999", sheet.CursorText);
        sheet.AddSum();
        Assert.True(sheet.IsEditing);
        sheet.CancelEdit();
        Assert.Empty(sheet.Sheet.UsedCells);
    }

    /// <summary>The clock of the tests shows Friday, 25 December 2026.</summary>
    [Fact]
    public void Calendar_EntryAdded_IsShownAndCanBeDeleted()
    {
        CalendarViewModel calendar = _anna.Open<CalendarViewModel>("calendar");
        Assert.Equal("December 2026", calendar.MonthText);
        Assert.Equal(42, calendar.Days.Count);
        calendar.Move(7);
        Assert.Equal("January 2027", calendar.MonthText);
        Assert.Equal(new DateOnly(2027, 1, 1), calendar.Selected);

        calendar.NewText = "Sail to Venice";
        calendar.NewTime = "25:00";
        calendar.AddCommand.Execute(null);
        Assert.Equal("Type the time as 14:30.", calendar.Message);
        calendar.NewTime = "9:30";
        calendar.ChangeRepetition();
        calendar.ChangeRepetition();
        calendar.AddCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => calendar.Entries.Count == 1);

        Assert.Equal("09:30, weekly", calendar.Entries[0].Detail);
        Assert.Equal(5, calendar.Days.Count(day => day.Texts.Count == 1 && !day.IsOther));
        Assert.Equal("", calendar.NewText);
        calendar.Entries[0].DeleteCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => calendar.IsEmpty);
    }

    [Fact]
    public void Clock_AlarmSet_IsListedAndSwitched()
    {
        ClockViewModel clock = _anna.Open<ClockViewModel>("clock");
        clock.NewAlarmTime = "7:15";
        clock.NewAlarmText = "Wake the crew";
        foreach (DayToggleViewModel day in clock.NewDays.Take(5))
        {
            day.ToggleCommand.Execute(null);
        }

        clock.AddAlarmCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => clock.Alarms.Count == 1);
        Assert.Equal("Wake the crew, on weekdays", clock.Alarms[0].Detail);
        Assert.Equal("Next: Mo, 07:15", clock.NextAlarmText);
        Assert.Equal(new Alarm(new TimeOnly(7, 15), AlarmDays.Weekdays, "Wake the crew", true), Assert.Single(_anna.Test.Context.Runtime.Alarms.Load(_anna.Desktop.Session)));

        clock.Alarms[0].IsOn = false;
        LoggedInDesktop.WaitUntil(() => !clock.Alarms[0].IsOn);
        Assert.Equal("", clock.NextAlarmText);
        clock.Alarms[0].DeleteCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => clock.HasNoAlarms);
    }

    [Fact]
    public void Clock_TimersAndStopwatch_FollowTheTime()
    {
        ClockViewModel clock = _anna.Open<ClockViewModel>("clock");
        clock.NewTimerText = "Tea";
        clock.AddTimer(3);
        clock.AddTimer(1);
        _anna.Test.Volume.Clock.Advance(TimeSpan.FromSeconds(30));
        clock.Refresh();
        Assert.Equal(["1 min 00:30", "Tea 02:30"], clock.Timers.Select(timer => $"{timer.Text} {timer.Remaining}"));
        clock.Timers[1].DeleteCommand.Execute(null);
        Assert.Single(clock.Timers);

        clock.StartOrStop();
        _anna.Test.Volume.Clock.Advance(TimeSpan.FromSeconds(61.5));
        clock.LapOrReset();
        _anna.Test.Volume.Clock.Advance(TimeSpan.FromSeconds(2));
        clock.LapOrReset();
        clock.StartOrStop();
        _anna.Test.Volume.Clock.Advance(TimeSpan.FromSeconds(100));

        Assert.Equal("01:03.5", clock.StopwatchText);
        Assert.Equal([new LapViewModel("Lap 2", "00:02.0", "01:03.5"), new LapViewModel("Lap 1", "01:01.5", "01:01.5")], clock.Laps);
        clock.LapOrReset();
        Assert.Equal("00:00.0", clock.StopwatchText);
        Assert.Empty(clock.Laps);
    }

    [Fact]
    public void Notes_WrittenSearchedAndDeleted_AreOrdinaryFiles()
    {
        NotesViewModel notes = _anna.Open<NotesViewModel>("notes");
        notes.CreateCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => notes.HasSelected);
        notes.Text = "Provisions\nrope, tar";
        Assert.True(notes.IsUnsaved);

        // Another note is chosen before the text was saved by itself.
        notes.CreateCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => notes.Notes.Count == 2);
        notes.Text = "Weather";
        LoggedInDesktop.WaitUntil(() =>
        {
            notes.Refresh();
            return File.Exists(_anna.Test.Volume.Directory + "/Home/anna/Notes/note-2.txt") && !notes.IsUnsaved && _anna.Test.Log.Count(line => line == "notes saved") == 2;
        });
        Assert.Equal("Provisions\nrope, tar", _anna.Test.Volume.ReadFile("/Home/anna/Notes/note-1.txt"));
        Assert.Equal("Weather", _anna.Test.Volume.ReadFile("/Home/anna/Notes/note-2.txt"));
        Assert.Equal(["Weather", "Provisions"], notes.Notes.Select(note => note.Title));

        notes.Selected = null;
        notes.SearchText = "ROPE";
        Assert.Equal("Provisions", Assert.Single(notes.Notes).Title);
        notes.Selected = notes.Notes[0];
        notes.SearchText = "";
        Assert.Equal(["Weather", "Provisions"], notes.Notes.Select(note => note.Title));
        notes.DeleteCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => notes.Notes.Count == 1);
        Assert.Equal("Weather", notes.Text);
    }

    [Fact]
    public void Notes_ClosedWhileTyping_AreSaved()
    {
        NotesViewModel notes = _anna.Open<NotesViewModel>("notes");
        notes.CreateCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => notes.HasSelected);
        notes.Text = "Do not lose me";

        _anna.Desktop.CloseActive();

        LoggedInDesktop.WaitUntil(() => _anna.Desktop.Windows.Count == 0);
        Assert.Equal("Do not lose me", _anna.Test.Volume.ReadFile("/Home/anna/Notes/note-1.txt"));
    }

    [Fact]
    public void Player_PlaysPausesSeeksAndGoesOn()
    {
        WriteWave("a.wav", seconds: 10);
        WriteWave("b.wav", seconds: 1);
        _anna.Desktop.OpenFile(_anna.Test.Volume.System.Files.GetEntry(_anna.Desktop.Session.Identity, _anna.Desktop.Session.Resolve("a.wav")));
        PlayerViewModel player = _anna.Desktop.Windows.Select(window => window.Content).OfType<PlayerViewModel>().Single();
        LoggedInDesktop.WaitUntil(() => player.IsPlaying);
        Assert.Equal(("a", "00:10"), (player.Title, player.DurationText));
        Assert.Equal(["a", "b"], player.Tracks.Select(track => track.Title));

        player.Progress = 0.5;
        Assert.Equal("00:05", player.PositionText);
        player.PlayOrPause();
        LoggedInDesktop.WaitUntil(() => _anna.Test.Context.Runtime.Sound.Current is null);
        player.Refresh();
        Assert.Equal("00:05", player.PositionText);
        player.PlayOrPause();
        LoggedInDesktop.WaitUntil(() => player.IsPlaying);

        // At the end the next one follows, and after the last one it is quiet.
        _anna.Test.Sound.PlayAll();
        player.Refresh();
        LoggedInDesktop.WaitUntil(() => player is { IsPlaying: true, Title: "b" });
        _anna.Test.Sound.PlayAll();
        player.Refresh();
        Assert.False(player.IsPlaying);

        // The same file again does not open another window.
        _anna.Desktop.OpenFile(_anna.Test.Volume.System.Files.GetEntry(_anna.Desktop.Session.Identity, _anna.Desktop.Session.Resolve("a.wav")));
        LoggedInDesktop.WaitUntil(() => player is { IsPlaying: true, Title: "a" });
        Assert.Single(_anna.Desktop.Windows);
        _anna.Desktop.CloseActive();
        LoggedInDesktop.WaitUntil(() => _anna.Test.Context.Runtime.Sound.Current is null);
    }

    [Theory]
    [InlineData(InterfaceLanguage.English)]
    [InlineData(InterfaceLanguage.Russian)]
    [InlineData(InterfaceLanguage.Italian)]
    public void Lists_HaveATextForEachValue(InterfaceLanguage language)
    {
        var texts = TextSet.For(language).Apps;

        Assert.Equal(Enum.GetValues<Core.Applications.Drawing.DrawingTool>().Length, texts.ToolNames.Count);
        Assert.Equal(Enum.GetValues<Repetition>().Length, texts.RepetitionNames.Count);
        Assert.Equal((7, 12, 3), (texts.ShortDays.Count, texts.MonthNames.Count, texts.Difficulties.Count));
    }

    private static void Type(SheetViewModel sheet, string text)
    {
        sheet.BeginEdit(text);
        sheet.Commit();
        sheet.Move(0, 1);
    }

    private void WriteWave(string name, int seconds)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            int length = seconds * 8000;
            writer.Write("RIFF"u8);
            writer.Write(36 + length);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(8000);
            writer.Write(8000);
            writer.Write((short)1);
            writer.Write((short)8);
            writer.Write("data"u8);
            writer.Write(length);
            writer.Write(new byte[length]);
        }

        File.WriteAllBytes($"{_anna.Test.Volume.Directory}/Home/anna/{name}", stream.ToArray());
    }
}
