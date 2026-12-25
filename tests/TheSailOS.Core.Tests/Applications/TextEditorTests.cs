using TheSailOS.Core.Applications;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Applications;

public sealed class TextEditorTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Edit_ExistingFile_SavesTheChanges()
    {
        _shell.Volume.WriteFile("/Home/anna/a.txt", "one\r\ntwo\r\nthree\r\n");
        _shell.Screen.Press(ConsoleKey.DownArrow).Press(ConsoleKey.K, control: true).Press(ConsoleKey.End).Type("!").Type("\n").Type("four")
            .Press(ConsoleKey.S, control: true).Press(ConsoleKey.Q, control: true);

        Assert.Equal(ExitCode.Success, _shell.Execute("textedit a.txt"));

        Assert.Equal("one\nthree!\nfour\n", _shell.Volume.ReadFile("/Home/anna/a.txt"));
        Assert.Equal("", _shell.Screen.Text);
    }

    [Fact]
    public void Edit_LeavingWithChanges_AsksFirst()
    {
        _shell.Screen.Type("new").Press(ConsoleKey.Q, control: true).Type("n").Press(ConsoleKey.Q, control: true).Press(ConsoleKey.Y);

        Assert.Equal(ExitCode.Success, _shell.Execute("edit new.txt"));

        Assert.Equal(ExitCode.Failure, _shell.Execute("test -e new.txt"));
    }

    [Fact]
    public void Edit_FileOfSomebodyElse_IsDeniedAtOnce()
    {
        Assert.Equal(ExitCode.Denied, _shell.Execute("textedit /System/users.db"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("textedit /Home/root/new.txt"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("echo a | textedit a.txt | cat; test -e a.txt"));
    }

    [Fact]
    public void Document_EditingAcrossLines_KeepsTheTextWhole()
    {
        var document = new TextDocument("ab\ncd");
        document.MoveTo(1, 0);
        document.DeleteBack();
        Assert.Equal("abcd", document.Text);
        document.InsertLineEnd();
        document.MoveLeft();
        document.Delete();
        document.Insert('-');
        Assert.Equal("ab-cd", document.Text);
        document.MoveTo(9, 9);
        document.Delete();
        Assert.Equal((0, 5), (document.Row, document.Column));
        document.DeleteLine();
        Assert.Equal("", document.Text);
    }

    [Fact]
    public void Document_FindNext_StartsAgainAtTheTop()
    {
        var document = new TextDocument("Tea\ncoffee\ntea");

        Assert.True(document.FindNext("tea"));
        Assert.Equal(2, document.Row);
        Assert.True(document.FindNext("tea"));
        Assert.Equal(0, document.Row);
        Assert.False(document.FindNext("milk"));
    }
}
