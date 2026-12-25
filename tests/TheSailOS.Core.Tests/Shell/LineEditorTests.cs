using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Tests.Shell;

public sealed class LineEditorTests
{
    private static readonly string[] s_history = ["ls", "read a.txt", "ls -a", "echo hi"];
    private static readonly string[] s_names = ["read", "reboot", "rename"];

    [Fact]
    public void ReadLine_EditingInTheMiddle_ChangesTextAndScreen()
    {
        FakeScreen screen = new FakeScreen(40, 5).Type("helo wrld").Press(ConsoleKey.LeftArrow, 3).Type("o")
            .Press(ConsoleKey.Home).Press(ConsoleKey.RightArrow, 3).Type("l").Press(ConsoleKey.End).Type("!")
            .Press(ConsoleKey.LeftArrow, control: true).Press(ConsoleKey.Delete).Type("W\n");

        Assert.Equal("hello World!", Read(screen));
        Assert.Equal("> hello World!", screen.Text);
    }

    [Theory]
    [InlineData(ConsoleKey.U, "third")]
    [InlineData(ConsoleKey.K, "first second ")]
    [InlineData(ConsoleKey.W, "first third")]
    public void ReadLine_ControlKeys_RemoveParts(ConsoleKey key, string expected)
    {
        FakeScreen screen = new FakeScreen(40, 5).Type("first second third").Press(ConsoleKey.LeftArrow, 5)
            .Press(key, control: true).Type("\n");

        Assert.Equal(expected, Read(screen));
        Assert.Equal("> " + expected.TrimEnd(), screen.Text);
    }

    /// <summary>The line is longer than the screen is wide and the screen scrolls while it is typed and edited.</summary>
    [Fact]
    public void ReadLine_LongLineAtTheBottom_StaysInOrder()
    {
        var screen = new FakeScreen(10, 4);
        screen.Write("one\ntwo\nthree\n");
        screen.Type("abcdefghijklmnopqrst").Press(ConsoleKey.Home).Type("12").Press(ConsoleKey.Backspace)
            .Press(ConsoleKey.End).Type("U").Press(ConsoleKey.UpArrow).Type("\n");

        Assert.Equal("1abcdefghijklmnopqrstU", Read(screen));
        Assert.Equal("> 1abcdefg\nhijklmnopq\nrstU", screen.Text);
    }

    [Fact]
    public void ReadLine_LineFillsTheRowExactly_CursorGoesToTheNextOne()
    {
        FakeScreen screen = new FakeScreen(10, 3).Type("12345678").Press(ConsoleKey.Backspace).Type("x")
            .Press(ConsoleKey.LeftArrow, 2).Type("y\n");

        Assert.Equal("123456y7x", Read(screen));
        Assert.Equal("> 123456y7\nx", screen.Text);
    }

    [Fact]
    public void ReadLine_UpAndDown_GoThroughTheHistory()
    {
        Assert.Equal("ls -a", Read(new FakeScreen(40, 5).Press(ConsoleKey.UpArrow, 2).Type("\n")));
        Assert.Equal("ls", Read(new FakeScreen(40, 5).Press(ConsoleKey.UpArrow, 9).Type("\n")));
        Assert.Equal("echo hi", Read(new FakeScreen(40, 5).Press(ConsoleKey.UpArrow, 3).Press(ConsoleKey.DownArrow, 2).Type("\n")));
        Assert.Equal("new", Read(new FakeScreen(40, 5).Type("new").Press(ConsoleKey.UpArrow).Press(ConsoleKey.DownArrow).Type("\n")));
    }

    [Fact]
    public void ReadLine_UpWithATypedStart_FindsMatchingCommandsOnly()
    {
        FakeScreen screen = new FakeScreen(40, 5).Type("ls").Press(ConsoleKey.UpArrow, 2).Press(ConsoleKey.DownArrow).Type("\n");

        Assert.Equal("ls -a", Read(screen));
        Assert.Equal("> ls -a", screen.Text);
    }

    [Fact]
    public void ReadLine_ControlC_GivesUpTheLine()
    {
        FakeScreen screen = new FakeScreen(40, 5).Type("shutdown").Press(ConsoleKey.C, control: true).Type("rest");

        Assert.Null(Read(screen));
        Assert.Equal(4, screen.WaitingKeys);
        Assert.Equal("> shutdown^C", screen.Text);
    }

    [Fact]
    public void ReadLine_Tab_CompletesTheCommonPartAndThenLists()
    {
        FakeScreen screen = new FakeScreen(30, 8).Type("re\t\tn\t\n");

        Assert.Equal("rename ", Read(screen));
        Assert.Equal("> re\nread    reboot  rename\n> rename", screen.Text);
    }

    [Fact]
    public void ReadLine_ControlL_ClearsTheScreenAndKeepsTheLine()
    {
        var screen = new FakeScreen(30, 5);
        screen.Write("old\nold\n");
        screen.Type("abc").Press(ConsoleKey.L, control: true).Type("d\n");

        Assert.Equal("abcd", Read(screen));
        Assert.Equal("> abcd", screen.Text);
    }

    private static string? Read(FakeScreen screen) =>
        new LineEditor(screen).ReadLine(() => screen.Write("> "), s_history, CompleteWord);

    private static Completion CompleteWord(string line, int cursor) =>
        new(0, [.. s_names
            .Where(name => name.StartsWith(line[..cursor], StringComparison.Ordinal))
            .Select(name => new CompletionCandidate(name, name, IsFinal: true))]);
}
