using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class TimeTravelCommandTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Undo_ChangedFile_SaysWhatItTookBack()
    {
        _shell.Execute("echo one > a.txt; echo two > a.txt");

        Assert.Equal(ExitCode.Success, _shell.Execute("undo"));
        Assert.Equal("Taken back: changed /Home/anna/a.txt\n", _shell.Output);
        _shell.Execute("read a.txt");
        Assert.Equal("one\n", _shell.Output);
        Assert.Equal(ExitCode.Success, _shell.Execute("redo"));
        _shell.Execute("read a.txt");
        Assert.Equal("two\n", _shell.Output);
    }

    [Fact]
    public void Undo_NothingWasDone_Fails()
    {
        Assert.Equal(ExitCode.Failure, _shell.Execute("undo"));
        Assert.Contains("nothing to take back", _shell.Error, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Failure, _shell.Execute("redo"));
    }

    [Fact]
    public void Undo_List_DescribesTheSteps()
    {
        _shell.Execute("echo one > a.txt; mv a.txt b.txt; trash b.txt; undo; snapshot before the storm");

        Assert.Equal(ExitCode.Success, _shell.Execute("undo -l"));

        string[] lines = _shell.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(5, lines.Length);
        Assert.EndsWith("created /Home/anna/a.txt", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("renamed /Home/anna/a.txt to b.txt", lines[1], StringComparison.Ordinal);
        Assert.EndsWith("put /Home/anna/b.txt into the trash  (taken back)", lines[2], StringComparison.Ordinal);
        Assert.EndsWith("took back step 3: /Home/anna/b.txt", lines[3], StringComparison.Ordinal);
        Assert.EndsWith("snapshot \"before the storm\"", lines[4], StringComparison.Ordinal);
    }

    [Fact]
    public void Undo_Step_TakesBackOnlyThatOne()
    {
        _shell.Execute("echo one > a.txt; echo two > b.txt");

        Assert.Equal(ExitCode.Success, _shell.Execute("undo 1"));
        Assert.Equal(ExitCode.Success, _shell.Execute("read b.txt"));
        Assert.NotEqual(ExitCode.Success, _shell.Execute("read a.txt"));
        Assert.NotEqual(ExitCode.Success, _shell.Execute("undo 1"));
        Assert.Contains("already", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Versions_ShowsComparesAndRestores()
    {
        _shell.Execute("echo one > a.txt; echo two >> a.txt; echo three > a.txt");

        Assert.Equal(ExitCode.Success, _shell.Execute("versions a.txt"));
        Assert.Equal(2, _shell.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        _shell.Execute("versions -p 1 a.txt");
        Assert.Equal("one\ntwo\n", _shell.Output);
        _shell.Execute("versions -d 1 a.txt");
        Assert.Equal("- one\n- two\n+ three\n", _shell.Output);
        Assert.NotEqual(ExitCode.Success, _shell.Execute("versions -p 9 a.txt"));

        Assert.Equal(ExitCode.Success, _shell.Execute("restore -n 2 a.txt"));
        _shell.Execute("read a.txt");
        Assert.Equal("one\n", _shell.Output);
        _shell.Execute("undo; read a.txt");
        Assert.EndsWith("three\n", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_DeletedFile_ComesBack()
    {
        _shell.Execute("echo one > a.txt; rm a.txt");

        Assert.Equal(ExitCode.Success, _shell.Execute("restore a.txt"));
        _shell.Execute("read a.txt");
        Assert.Equal("one\n", _shell.Output);
    }

    [Fact]
    public void Restore_DirectoryToATime_TakesTheStateOfThen()
    {
        _shell.Execute("mkdir d; echo one > d/a.txt");
        _shell.Volume.Clock.Advance(TimeSpan.FromHours(1));
        _shell.Execute("echo two > d/a.txt; echo new > d/b.txt");

        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("restore d"));
        Assert.Equal(ExitCode.Success, _shell.Execute("restore -t '2026-12-25 12:30' d"));
        _shell.Execute("read d/a.txt d/b.txt");
        Assert.Equal("one\nnew\n", _shell.Output);
    }

    [Fact]
    public void Restore_Settings_OnlyForAdministrators()
    {
        _shell.LogInAs("root").Execute("settings log.files 9");

        Assert.Equal(ExitCode.Denied, _shell.LogInAs("anna").Execute("restore -s -b 1"));
        Assert.Equal(9, _shell.System.Settings["log.files"]);
        Assert.Equal(ExitCode.Success, _shell.LogInAs("root").Execute("restore -s -b 1"));
        Assert.Equal(4, _shell.System.Settings["log.files"]);
        Assert.Equal(ExitCode.Success, _shell.Execute("undo"));
        Assert.Equal(9, _shell.System.Settings["log.files"]);
    }

    [Theory]
    [InlineData("restore /Home/anna/d")]
    [InlineData("restore /Home/anna/nothing")]
    [InlineData("restore -b 1 /Home/anna")]
    [InlineData("versions /Home/anna/nothing")]
    [InlineData("versions /Home/anna/d/a.txt")]
    public void OtherUsers_LearnNothing(string line)
    {
        _shell.Execute("mkdir d; echo one > d/a.txt; echo two > d/a.txt");
        _shell.System.Users.Create("boris", "one more password", isAdministrator: false);

        Assert.Equal(ExitCode.Denied, _shell.LogInAs("boris").Execute(line));
    }

    [Fact]
    public void Versions_Forget_AsksFirst()
    {
        _shell.Execute("echo one > a.txt; echo two > a.txt");

        Assert.Equal(ExitCode.Failure, _shell.Execute("versions -x a.txt", "no"));
        Assert.Equal(ExitCode.Success, _shell.Execute("versions a.txt"));
        Assert.Equal(ExitCode.Success, _shell.Execute("versions -x a.txt", "yes"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("versions a.txt"));
        Assert.Equal(ExitCode.Success, _shell.Execute("read a.txt"));
    }

    [Fact]
    public void Versions_ForgetAfterTheTrashWasEmptied_LeavesNothing()
    {
        _shell.Execute("echo secret > a.txt; echo other > b.txt; trash b.txt a.txt");
        _shell.Execute("trash -e", "yes");
        Assert.Equal(13, _shell.System.History.Usage.Bytes);

        Assert.Equal(ExitCode.Success, _shell.Execute("versions -x a.txt", "yes"));

        Assert.Equal(6, _shell.System.History.Usage.Bytes);
        Assert.DoesNotContain(_shell.System.History.Steps.SelectMany(step => step.Changes), change => change.Subject.EndsWith("/a.txt", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("undo x")]
    [InlineData("undo 1 2")]
    [InlineData("versions")]
    [InlineData("versions -q a")]
    [InlineData("restore")]
    [InlineData("restore -s")]
    [InlineData("restore -n 1 -b 2 a")]
    [InlineData("restore -t yesterday a")]
    [InlineData("snapshot -q")]
    public void WrongArguments_ShowTheUsage(string line) => Assert.Equal(ExitCode.InvalidUsage, _shell.Execute(line));

    /// <summary>The trash and the time machine work on the same files.</summary>
    [Fact]
    public void Trash_EmptiedAndTakenBack_HasItsFilesAgain()
    {
        _shell.Execute("echo one > a.txt; echo two > b.txt; trash a.txt b.txt");
        _shell.Execute("trash -e", "yes");
        _shell.Execute("trash -l");
        Assert.Empty(_shell.Output);

        Assert.Equal(ExitCode.Success, _shell.Execute("undo"));
        _shell.Execute("trash -l");
        Assert.Contains("/Home/anna/a.txt", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Success, _shell.Execute("trash -r 2"));
        _shell.Execute("read b.txt");
        Assert.Equal("two\n", _shell.Output);
    }

    [Fact]
    public void User_Renamed_KeepsTheHistory()
    {
        _shell.Execute("echo one > a.txt; echo two > a.txt");
        Assert.Equal(ExitCode.Success, _shell.Execute("changeusername maria"));

        Assert.Equal(ExitCode.Success, _shell.Execute("undo"));
        Assert.Equal("Taken back: changed /Home/maria/a.txt\n", _shell.Output);
    }

    [Fact]
    public void User_Deleted_LeavesNoVersions()
    {
        _shell.Execute("echo secret > a.txt; echo two > a.txt");
        _shell.Runtime.Accounts.Delete("root", "anna");

        Assert.DoesNotContain(_shell.System.History.Steps.SelectMany(step => step.Changes), change => change.Subject.StartsWith("/Home/anna", StringComparison.Ordinal));
        Assert.Equal(0, _shell.System.History.Usage.Bytes);
    }
}
