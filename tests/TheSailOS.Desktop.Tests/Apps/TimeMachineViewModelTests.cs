using TheSailOS.Core.History;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps.Files;
using TheSailOS.Desktop.Apps.TimeTravel;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Tests.Apps;

public sealed class TimeMachineViewModelTests : IDisposable
{
    private readonly LoggedInDesktop _anna = new("anna", TemporarySystem.AnnaPassword);

    public void Dispose() => _anna.Dispose();

    [Fact]
    public void Open_WithoutAnyHistory_ShowsNow()
    {
        TimeMachineViewModel machine = Open();

        Assert.Single(machine.Marks);
        Assert.Equal("Now", machine.MomentText);
        Assert.Equal(["Documents", "Downloads"], machine.Entries.Select(entry => entry.Name));
        Assert.False(machine.CanTakeBack);
        Assert.False(machine.CanRestoreFolder);
    }

    [Fact]
    public void SelectedIndex_Beginning_ShowsTheFilesBeforeTheFirstStep()
    {
        Write("a.txt", "one");
        Write("a.txt", "two");
        TimeMachineViewModel machine = Open();
        Assert.Equal(3, machine.Marks.Count);

        machine.SelectedIndex = 0;
        LoggedInDesktop.WaitUntil(() => machine.Entries.Count == 2);
        Assert.Equal("Before the first change", machine.MomentText);

        machine.SelectedIndex = 1;
        LoggedInDesktop.WaitUntil(() => machine.Entries.Count == 3);
        machine.SelectedEntry = machine.Entries.Single(entry => entry.Name == "a.txt");
        LoggedInDesktop.WaitUntil(() => machine.Differences.Count == 2);
        Assert.Equal(["−", "+"], machine.Differences.Select(line => line.Mark));
        Assert.Equal("Created ~/a.txt", machine.StepText);
        Assert.Equal("changed since", machine.SelectedEntry.StateText);
    }

    [Fact]
    public void TakeBack_ChosenStep_LeavesTheOthers()
    {
        Write("a.txt", "one");
        Write("b.txt", "two");
        TimeMachineViewModel machine = Open();
        machine.SelectedIndex = 1;
        LoggedInDesktop.WaitUntil(() => machine.CanTakeBack);

        machine.TakeBackCommand.Execute(null);

        LoggedInDesktop.WaitUntil(() => machine is { IsIdle: true, Message: not null });
        Assert.Equal("Taken back: Created ~/a.txt", machine.Message);
        Assert.False(File.Exists(_anna.Test.Volume.Directory + "/Home/anna/a.txt"));
        Assert.Equal("two", _anna.Test.Volume.ReadFile("/Home/anna/b.txt"));
        Assert.True(machine.Marks[1].IsFaded);
    }

    [Fact]
    public void Open_File_ShowsItsVersionsAndDeletesThemForGood()
    {
        Write("a.txt", "one");
        Write("a.txt", "two");
        Write("b.txt", "other");
        TimeMachineViewModel machine = Open();
        machine.Open(_anna.Desktop.Session.Resolve("a.txt"));
        LoggedInDesktop.WaitUntil(() => machine is { ShowsVersions: true, Versions.Count: 2 });
        Assert.Equal("Now", machine.SelectedVersion?.Time);

        machine.SelectedVersion = machine.Versions[0];
        LoggedInDesktop.WaitUntil(() => machine.CanRestore);
        machine.ForgetCommand.Execute(null);
        _anna.Accept();

        LoggedInDesktop.WaitUntil(() => machine is { IsIdle: true, Versions.Count: 1 });
        Assert.DoesNotContain(_anna.Test.Volume.System.History.Steps.SelectMany(step => step.Changes), change => change.Subject.EndsWith("a.txt", StringComparison.Ordinal));
        Assert.Equal("two", _anna.Test.Volume.ReadFile("/Home/anna/a.txt"));
    }

    [Fact]
    public void RestoreSystemSettings_NeedsAnAdministrator()
    {
        _anna.Test.Volume.System.Settings.Set("log.files", 9, "root");
        TimeMachineViewModel machine = Open();
        machine.ShowSettingsCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => machine.ShowsSettings);

        // Anna does not see the steps of others, so she makes one of her own first.
        Write("a.txt", "one");
        _anna.Test.Volume.System.Settings.Set("log.files", 12, "root");
        machine.Refresh();
        LoggedInDesktop.WaitUntil(() => machine.Marks.Count == 2);
        machine.SelectedIndex = 0;
        LoggedInDesktop.WaitUntil(() => machine.HasSystemSettings);
        Assert.Equal(new PastSettingViewModel("log.files", "9", "12", IsSystem: true), Assert.Single(machine.Settings));

        machine.RestoreSystemSettingsCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => _anna.Root.Dialog is not null);
        Assert.True(_anna.Root.Dialog!.NeedsAccount);
        _anna.Root.Dialog.CancelCommand.Execute(null);
        Assert.Equal(12, _anna.Test.Volume.System.Settings["log.files"]);
    }

    /// <summary>Somebody clicks on the timeline before it is there completely. The needle must not jump back.</summary>
    [Fact]
    public void SelectedIndex_ChangedWhileLoading_Stays()
    {
        Write("a.txt", "one");
        Write("a.txt", "two");
        TimeMachineViewModel machine = Open();
        LoggedInDesktop.WaitUntil(() => machine.Marks.Count == 3);

        Task loading = machine.ShowSettingsCommand.ExecuteAsync(null);
        machine.SelectedIndex = 1;

        LoggedInDesktop.WaitUntil(() => loading.IsCompleted);
        Assert.Equal(1, machine.SelectedIndex);
    }

    /// <summary>Before the first change there was no file, only the preferences of a new user.</summary>
    [Fact]
    public void RestoreOwnSettings_BeforeTheFirstChange_BringsBackThoseOfANewUser()
    {
        _anna.Desktop.Change(_anna.Desktop.Preferences with { Theme = DesktopTheme.Day, Language = InterfaceLanguage.Italian });
        LoggedInDesktop.WaitUntil(() => History.Steps.Count == 1);
        TimeMachineViewModel machine = Open();
        LoggedInDesktop.WaitUntil(() => machine.Marks.Count == 2);
        machine.ShowSettingsCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => machine.ShowsSettings);

        machine.SelectedIndex = 0;
        LoggedInDesktop.WaitUntil(() => machine.Settings.Count == 2);
        Assert.Contains(new PastSettingViewModel("theme", "night", "day", IsSystem: false), machine.Settings);
        machine.RestoreOwnSettingsCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => History.Steps.Count == 2);
        _anna.Desktop.Refresh();

        LoggedInDesktop.WaitUntil(() => _anna.Desktop.Preferences.Theme == DesktopTheme.Night);
        Assert.Equal(InterfaceLanguage.English, _anna.Desktop.Preferences.Language);
    }

    /// <summary>Somebody types undo in a terminal: the desktop has to follow.</summary>
    [Fact]
    public void Desktop_PreferencesWereTakenBack_FollowsThem()
    {
        _anna.Desktop.Change(_anna.Desktop.Preferences with { Theme = DesktopTheme.Day });
        LoggedInDesktop.WaitUntil(() => History.Steps.Count == 1);
        _anna.Desktop.Change(_anna.Desktop.Preferences with { Accent = AccentColor.Teal });
        LoggedInDesktop.WaitUntil(() => History.Steps.Count == 2);

        _anna.Test.Volume.System.TimeMachine.Undo(_anna.Desktop.Session.Identity);
        _anna.Desktop.Refresh();

        LoggedInDesktop.WaitUntil(() => _anna.Desktop.Preferences.Accent != AccentColor.Teal);
        Assert.Equal(DesktopTheme.Day, _anna.Desktop.Preferences.Theme);
        Assert.Equal(3, History.Steps.Count);
    }

    [Fact]
    public void Files_Undo_BringsBackADeletedFileButKeepsTexts()
    {
        Write("a.txt", "one");
        FilesViewModel files = _anna.Open<FilesViewModel>("files");
        LoggedInDesktop.WaitUntil(() => files.Folder is { IsBusy: false });
        files.Folder!.Selection.Add(files.Folder.Items.Single(item => item.Name == "a.txt"));
        files.Folder.DeleteCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => files.Folder is { IsBusy: false } && files.Folder.Items.All(item => item.Name != "a.txt"));
        Write("b.txt", "1");
        Write("b.txt", "2");

        files.Folder.UndoCommand.Execute(null);

        LoggedInDesktop.WaitUntil(() => files.Folder.Items.Any(item => item.Name == "a.txt"));
        Assert.Equal("one", _anna.Test.Volume.ReadFile("/Home/anna/a.txt"));
        Assert.Equal("2", _anna.Test.Volume.ReadFile("/Home/anna/b.txt"));
    }

    [Theory]
    [InlineData(InterfaceLanguage.English)]
    [InlineData(InterfaceLanguage.Russian)]
    [InlineData(InterfaceLanguage.Italian)]
    public void StepActions_HaveATextInEveryLanguage(InterfaceLanguage language) =>
        Assert.Equal(Enum.GetValues<StepAction>().Length, TextSet.For(language).Apps.StepActions.Count);

    private FileHistory History => _anna.Test.Volume.System.History;

    private TimeMachineViewModel Open()
    {
        TimeMachineViewModel machine = _anna.Open<TimeMachineViewModel>("timemachine");
        LoggedInDesktop.WaitUntil(() => machine.Entries.Count > 0);
        return machine;
    }

    private void Write(string name, string text)
    {
        _anna.Test.Volume.System.Files.WriteAllBytes(_anna.Desktop.Session.Identity, _anna.Desktop.Session.Resolve(name), System.Text.Encoding.UTF8.GetBytes(text));
        _anna.Test.Volume.Clock.Advance(TimeSpan.FromMinutes(2));
    }
}
