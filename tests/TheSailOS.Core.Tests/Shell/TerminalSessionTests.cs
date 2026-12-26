using TheSailOS.Core.Consoles;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class TerminalSessionTests : IDisposable
{
    private readonly ShellHarness _shell = new();
    private readonly TerminalScreen _screen = new(60, 10);
    private readonly List<string> _log = [];
    private readonly TerminalSession _terminal;
    private volatile bool _isEnded;

    public TerminalSessionTests()
    {
        _terminal = new TerminalSession(_shell.Runtime, "anna", _screen, line =>
        {
            lock (_log)
            {
                _log.Add(line);
            }
        });
        _terminal.Ended += () => _isEnded = true;
    }

    [Fact]
    public void Start_CommandsAreTyped_RunsThemUntilExit()
    {
        _terminal.Start();
        Type("echo hello | tr a-z A-Z\n");
        WaitFor("HELLO");
        Assert.Contains("anna ~> echo hello", Text, StringComparison.Ordinal);
        SailProcess process = Assert.Single(_shell.Runtime.Processes.Processes, process => process.Kind == ProcessKind.Shell);
        Assert.Equal(("terminal", "anna"), (process.Name, process.Owner));

        Type("exit\n");
        WaitUntil(() => _isEnded);
        Assert.Contains("terminal command finished with exit code 0", _log);
        Assert.DoesNotContain(_log, line => line.Contains("hello", StringComparison.Ordinal));
    }

    [Fact]
    public void Close_WhileACommandRuns_EndsIt()
    {
        _terminal.Start();
        Type("while true; do n=1; done\n");
        WaitUntil(() => _terminal.IsBusy);

        _terminal.Close();

        WaitUntil(() => _isEnded);
        Assert.DoesNotContain(_shell.Runtime.Processes.Processes, process => process.Kind == ProcessKind.Shell);
    }

    [Fact]
    public void Stop_FromTheListOfProcesses_EndsAWaitingTerminal()
    {
        _terminal.Start();
        WaitFor("anna ~>");
        SailProcess process = _shell.Runtime.Processes.Processes.Single(process => process.Kind == ProcessKind.Shell);

        Assert.Throws<UnauthorizedAccessException>(() => ProcessTable.Stop(process, _shell.System.Users.Get("root").Identity with { Name = "boris", Groups = [] }));
        ProcessTable.Stop(process, _shell.System.Users.Get("anna").Identity);

        WaitUntil(() => _isEnded);
    }

    [Fact]
    public void Resize_WhileALineIsTyped_GoesOnInTheSamePlace()
    {
        _terminal.Start();
        Type("echo 1; echo 2; echo 3; echo 4; echo 5; echo 6\necho ab");
        WaitFor("echo ab");

        _screen.Resize(60, 5);
        Type("cd\n");
        WaitFor("\nabcd");

        Assert.Equal(1, Text.Split("anna ~> echo abcd").Length - 1);
    }

    [Fact]
    public void Editor_InATerminal_SavesAFile()
    {
        _terminal.Start();
        Type("textedit note.txt\n");
        WaitFor("Ctrl+S save");
        Type("hello");
        Press(ConsoleKey.S);
        WaitFor("Saved.");
        Press(ConsoleKey.Q);
        Type("read note.txt\n");
        WaitFor("\nhello");
    }

    public void Dispose()
    {
        _terminal.Close();
        WaitUntil(() => _shell.Runtime.Processes.Processes.Count == 0);
        _shell.Dispose();
    }

    private string Text => _screen.GetText((0, 0), (_screen.LineCount, 0));

    private static void WaitUntil(Func<bool> condition) =>
        Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10)), "It did not happen in time.");

    private void WaitFor(string text) =>
        Assert.True(SpinWait.SpinUntil(() => Text.Contains(text, StringComparison.Ordinal), TimeSpan.FromSeconds(10)), $"'{text}' is missing in:\n{Text}");

    private void Type(string text)
    {
        foreach (char character in text)
        {
            _screen.Press(character == '\n'
                ? new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)
                : new ConsoleKeyInfo(character, ConsoleKey.NoName, false, false, false));
        }
    }

    private void Press(ConsoleKey key) => _screen.Press(new ConsoleKeyInfo('\0', key, false, false, control: true));
}
