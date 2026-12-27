using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps.Calculator;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Apps.Disks;
using TheSailOS.Desktop.Apps.Editor;
using TheSailOS.Desktop.Apps.Events;
using TheSailOS.Desktop.Apps.Monitor;

namespace TheSailOS.Desktop.Tests.Apps;

public sealed class ApplicationTests : IDisposable
{
    private readonly LoggedInDesktop _root = new("root", TemporarySystem.AdminPassword);

    [Fact]
    public void Editor_SavesUnderAnotherName_AsksBeforeItReplaces()
    {
        _root.Test.Volume.WriteFile("/Home/root/old.cs", "int a;");
        EditorViewModel editor = _root.Open<EditorViewModel>("editor");
        editor.Document.Insert("var b;");
        editor.NoteEdit();
        Assert.Equal("Untitled •", editor.WindowTitle);

        Wait(editor.SaveAsync());
        Assert.True(editor.IsError);
        editor.PathText = "~/old.cs";
        Task saving = editor.SaveAsync();
        _root.Accept();
        Wait(saving);

        Assert.Equal("var b;", _root.Test.Volume.ReadFile("/Home/root/old.cs"));
        Assert.Equal("old.cs", editor.WindowTitle);
        Assert.NotEmpty(editor.Highlighted!.GetTokens(0));
        Assert.DoesNotContain(_root.Test.Log, line => line.Contains("old", StringComparison.Ordinal));
    }

    [Fact]
    public void Editor_WithChanges_KeepsItsWindowUntilTheUserAgrees()
    {
        EditorViewModel editor = _root.Open<EditorViewModel>("editor");
        editor.Document.Insert("text");

        _root.Desktop.CloseActive();
        _root.Root.Dialog!.Cancel();
        Assert.Single(_root.Desktop.Windows);

        _root.Desktop.CloseActive();
        _root.Accept();
        LoggedInDesktop.WaitUntil(() => _root.Desktop.Windows.Count == 0);
    }

    [Fact]
    public void Editor_FileThatIsNoText_ShowsWhy()
    {
        File.WriteAllBytes(_root.Test.Volume.Directory + "/Home/root/x.bin", [1, 0, 2]);
        EditorViewModel editor = _root.Open<EditorViewModel>("editor");
        editor.PathText = "x.bin";

        Wait(editor.OpenPathAsync());

        Assert.Equal("This is not a text file.", editor.Message);
        Assert.Equal("", editor.Document.Text);
    }

    [Fact]
    public void Editor_FindAndReplace_CountsAndUndoesAtOnce()
    {
        EditorViewModel editor = _root.Open<EditorViewModel>("editor");
        editor.Document.Insert("sail Sail\nsails");
        editor.Wanted = "sail";
        editor.Replacement = "boat";

        editor.FindNext();
        Assert.Equal("sail", editor.Document.SelectedText);
        editor.ReplaceAll();
        Assert.Equal("Replaced: 3", editor.Message);
        Assert.Equal("boat boat\nboats", editor.Document.Text);
        editor.Undo();
        Assert.Equal("sail Sail\nsails", editor.Document.Text);
        editor.Wanted = "ship";
        editor.FindNext();
        Assert.True(editor.IsError);
    }

    [Fact]
    public void Monitor_StopsAProcessButNoService()
    {
        _root.Test.Context.Runtime.Services.Start("scheduler");
        Core.Processes.SailProcess job = _root.Test.Context.Runtime.Processes.Start(
            "job", "anna", Core.Processes.ProcessKind.Job, process => process.Sleep(TimeSpan.FromMinutes(1)));
        MonitorViewModel monitor = _root.Open<MonitorViewModel>("monitor");

        monitor.Selected = monitor.Processes.Single(row => row.Name == "scheduler");
        Assert.False(monitor.CanStop);
        monitor.Selected = monitor.Processes.Single(row => row.Name == "job");
        Assert.True(monitor.CanStop);
        monitor.Stop();

        LoggedInDesktop.WaitUntil(() => job.IsFinished);
        _root.Test.Context.Runtime.Services.Stop("scheduler");
        Assert.Equal("1 GiB of 2 GiB", monitor.MemoryText);
    }

    [Fact]
    public void Log_Filter_ShowsOnlyWhatFits()
    {
        _root.Test.Volume.System.Log.Write(Core.Logging.EventLevel.Error, "boris", "the mast broke");
        LogViewModel log = _root.Open<LogViewModel>("log");
        LoggedInDesktop.WaitUntil(() => log.Rows.Count > 1);
        Assert.Equal("the mast broke", log.Rows[0].Event.Message);

        log.IsImportantOnly = true;
        Assert.Equal("Error", Assert.Single(log.Rows).LevelText);
        log.IsImportantOnly = false;
        log.FilterText = "MAST";
        Assert.Single(log.Rows);
        log.FilterText = "nothing like it";
        Assert.Empty(log.Rows);
    }

    [Fact]
    public void Log_WithoutTheRights_NeedsAnAdministrator()
    {
        using var anna = new LoggedInDesktop("anna", TemporarySystem.AnnaPassword);
        LogViewModel log = anna.Open<LogViewModel>("log");
        Assert.False(log.IsAllowed);
        Wait(log.LoadAsync());
        Assert.Empty(log.Rows);

        Task allowing = log.AllowAsync();
        anna.Root.Dialog!.Name = "root";
        anna.Root.Dialog.Password = TemporarySystem.AdminPassword;
        anna.Root.Dialog.AcceptCommand.Execute(null);
        Wait(allowing);

        Assert.NotEmpty(log.Rows);
    }

    [Fact]
    public void Disks_SetUp_NeedsTheNameAndAnAdministrator()
    {
        DisksViewModel disks = _root.Open<DisksViewModel>("disks");
        LoggedInDesktop.WaitUntil(() => disks is { IsBusy: false, Disks.Count: 2, Directories.Count: > 0 });
        Assert.False(disks.Disks[0].CanSetUp);
        Assert.InRange(disks.Volume!.Percent, 21, 22);

        disks.Disks[1].SetUpCommand.Execute(null);
        _root.Root.Dialog!.Input = "sata0";
        Assert.False(_root.Root.Dialog.AcceptCommand.CanExecute(null));
        _root.Accept("sata1");
        Assert.Null(_root.Test.Disks.SetUpDisk);
        _root.Accept();

        LoggedInDesktop.WaitUntil(() => _root.Test.Disks.SetUpDisk == "sata1");
        LoggedInDesktop.WaitUntil(() => disks.Message == "sata1 is ready. Take the disc out and restart: the computer starts from it now.");
    }

    [Fact]
    public void Calculator_KeysAndHistory()
    {
        CalculatorViewModel calculator = _root.Open<CalculatorViewModel>("calculator");
        foreach (string key in new[] { "2", "*", "(", "3", "+", "4", ")", "9", "⌫" })
        {
            calculator.Press(key);
        }

        Assert.Equal("= 14", calculator.Preview);
        calculator.Evaluate();
        Assert.Equal("14", calculator.Expression);
        calculator.Press("/");
        calculator.Press("0");
        calculator.Evaluate();
        Assert.NotNull(calculator.Message);
        calculator.Press("C");
        calculator.Press("7");
        calculator.Evaluate();
        calculator.Press("sin(");
        Assert.Equal("sin(", calculator.Expression);
        calculator.Press("C");
        calculator.History[1].Use.Execute(null);
        Assert.Equal("14", calculator.Expression);
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1536, "1.5 KiB")]
    [InlineData(5.5e9, "5.1 GiB")]
    public void ByteText_Format_UsesTheFittingUnit(double bytes, string expected) => Assert.Equal(expected, ByteText.Format(bytes));

    public void Dispose() => _root.Dispose();

    private static void Wait(Task task) => LoggedInDesktop.WaitUntil(() => task.IsCompleted);
}
