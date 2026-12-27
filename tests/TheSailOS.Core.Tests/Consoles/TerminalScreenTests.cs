using TheSailOS.Core.Consoles;

namespace TheSailOS.Core.Tests.Consoles;

public sealed class TerminalScreenTests
{
    [Fact]
    public void Write_MoreThanTheScreen_KeepsTheLinesAbove()
    {
        var screen = new TerminalScreen(20, 4);

        for (int i = 1; i <= 6; i++)
        {
            screen.Write($"line {i}\n");
        }

        Assert.Equal(3, screen.HistoryCount);
        Assert.Equal((0, 3), (screen.CursorLeft, screen.CursorTop));
        Assert.Equal("line 1\nline 2\nline 3\nline 4\nline 5\nline 6\n", Text(screen));
    }

    [Fact]
    public void Write_LongLineAndControlCharacters_BehaveAsOnAConsole()
    {
        var screen = new TerminalScreen(20, 4);

        screen.Write(new string('x', 20) + "ab\b!\tc\rd", ConsoleColor.Red);

        Assert.Equal(new string('x', 20) + "\nd!      c", Text(screen).TrimEnd('\n'));
        var cells = new TerminalCell[3];
        screen.CopyLine(1, cells);
        Assert.Equal(new TerminalCell('d', ConsoleColor.Red), cells[0]);
    }

    [Fact]
    public void Write_EndlessOutput_ForgetsTheOldest()
    {
        var screen = new TerminalScreen(20, 4);

        for (int i = 0; i < 5000; i++)
        {
            screen.Write($"{i}\n");
        }

        Assert.InRange(screen.LineCount, 1000, 1300);
        Assert.EndsWith("4998\n4999\n", Text(screen), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(10, 12)]
    public void Resize_WithACursorInTheMiddle_KeepsItsLineUnderIt(int before, int after)
    {
        var screen = new TerminalScreen(20, before);
        screen.Write("one\ntwo\nthree\nfour\nfive> ");

        screen.Resize(30, after);
        screen.Resize(24, 5);
        screen.Write("typed");

        Assert.Equal("one\ntwo\nthree\nfour\nfive> typed", Text(screen).TrimEnd('\n'));
        Assert.Equal(11, screen.CursorLeft);
    }

    [Fact]
    public void Clear_RemovesTheHistoryToo()
    {
        var screen = new TerminalScreen(20, 4);
        screen.Write("secret\n\n\n\n\n\n");

        screen.Clear();

        Assert.Equal("", Text(screen).TrimEnd('\n'));
        Assert.Equal(0, screen.HistoryCount);
    }

    [Fact]
    public void GetText_PartOfTwoLines_LeavesOutSpacesAtTheEnd()
    {
        var screen = new TerminalScreen(20, 4);
        screen.Write("hello world\ngood day");

        Assert.Equal("world\ngood", screen.GetText((0, 6), (1, 4)));
        Assert.Equal("ello", screen.GetText((0, 1), (0, 5)));
    }

    [Fact]
    public async Task ReadKey_KeyFromAnotherThread_IsReturned()
    {
        var screen = new TerminalScreen(20, 4);
        Task<ConsoleKeyInfo> reading = Task.Run(screen.ReadKey, TestContext.Current.CancellationToken);

        screen.Press(new ConsoleKeyInfo('a', ConsoleKey.A, false, false, false));

        Assert.Equal('a', (await reading.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken)).KeyChar);
        Assert.False(screen.WaitForKey(TimeSpan.FromMilliseconds(10)));
    }

    [Fact]
    public async Task Close_SomebodyWaits_EndsTheWait()
    {
        var screen = new TerminalScreen(20, 4);
        Task<ConsoleKeyInfo> reading = Task.Run(screen.ReadKey, TestContext.Current.CancellationToken);

        screen.Close();

        await Assert.ThrowsAsync<OperationCanceledException>(() => reading.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
        Assert.True(screen.TakeInterrupt());
    }

    [Fact]
    public void TakeInterrupt_CtrlC_DropsWhatWasTypedBefore()
    {
        var screen = new TerminalScreen(20, 4);
        screen.Press(new ConsoleKeyInfo('a', ConsoleKey.A, false, false, false));
        Assert.False(screen.TakeInterrupt());
        screen.Press(new ConsoleKeyInfo('\x3', ConsoleKey.C, false, false, true));
        screen.Press(new ConsoleKeyInfo('b', ConsoleKey.B, false, false, false));

        Assert.True(screen.TakeInterrupt());
        Assert.False(screen.TakeInterrupt());
        Assert.Equal('b', screen.ReadKey().KeyChar);
    }

    private static string Text(TerminalScreen screen) => screen.GetText((0, 0), (screen.LineCount, 0)).TrimEnd('\n') + "\n";
}
