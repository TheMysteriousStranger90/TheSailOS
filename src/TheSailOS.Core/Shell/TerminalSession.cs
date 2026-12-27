using TheSailOS.Core.Consoles;
using TheSailOS.Core.Processes;

namespace TheSailOS.Core.Shell;

/// <summary>A shell in a window or for another machine. It has a session and a process of its own.</summary>
public sealed class TerminalSession
{
    private readonly SystemRuntime _runtime;
    private readonly ShellSession _session;
    private readonly ShellTerminal _terminal;
    private readonly InteractiveShell _shell;
    private readonly Action<string> _log;

    /// <param name="runtime">The running system.</param>
    /// <param name="userName">Who is logged in.</param>
    /// <param name="screen">Where it writes.</param>
    /// <param name="log">Gets the exit codes, never what was typed.</param>
    /// <param name="isRemote">Whether somebody types on another machine.</param>
    public TerminalSession(SystemRuntime runtime, string userName, TerminalScreen screen, Action<string> log, bool isRemote = false)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(screen);

        _runtime = runtime;
        _log = log;
        Screen = screen;

        // Not in the table of sessions: messages for the user already appear on the desktop.
        _session = new ShellSession(runtime.System.Users, userName) { IsAway = isRemote };
        _terminal = new ShellTerminal(
            new ScreenWriter(screen, ConsoleColor.Gray), new ScreenWriter(screen, ConsoleColor.Red), new ScreenPrompt(screen, isRemote ? null : runtime.Keyboard))
        {
            Screen = screen,
            IsInterrupted = screen.TakeInterrupt,
        };
        _shell = new InteractiveShell(
            runtime.Interpreter, runtime.Commands, runtime.System.Files, _terminal, screen, prompt => screen.Write(prompt, ConsoleColor.Magenta));
    }

    /// <summary>Raised on the thread of the shell when it has ended.</summary>
    public event Action? Ended;

    public TerminalScreen Screen { get; }

    public string DisplayDirectory => _session.IsActive ? _session.DisplayDirectory : "";

    /// <summary>Whether a command or a background job is running, which would end with the window.</summary>
    public bool IsBusy { get; private set; }

    /// <param name="directory">Where to begin instead of the home directory.</param>
    /// <exception cref="InvalidOperationException">There is not enough memory for another process.</exception>
    public void Start(Storage.SailPath? directory = null)
    {
        if (directory is not null)
        {
            _session.CurrentDirectory = _runtime.System.Files.Enter(_session.Identity, directory);
        }

        _runtime.Processes.Start("terminal", _session.UserName, ProcessKind.Shell, _ => Run(), Close);
    }

    /// <summary>Ends the shell and what it has started.</summary>
    public void Close()
    {
        _session.End();
        Screen.Close();
    }

    private void Run()
    {
        try
        {
            _shell.Run(
                _session,
                () => IsBusy = true,
                exitCode =>
                {
                    IsBusy = false;
                    if (exitCode is { } code)
                    {
                        _log($"terminal command finished with exit code {code}");
                    }
                },
                exception =>
                {
                    _log($"terminal error {exception.GetType().Name}");
                    _terminal.Error.WriteLine(exception.Message);
                });
        }
        finally
        {
            Ended?.Invoke();
        }
    }
}
