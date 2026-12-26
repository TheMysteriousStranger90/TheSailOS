using TheSailOS.Core;
using TheSailOS.Core.Consoles;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Graphics;

namespace TheSailOS.Kernel;

/// <summary>One console: lets users log in one after another and runs their commands.</summary>
internal sealed class ShellConsole
{
    private readonly SystemRuntime _runtime;
    private readonly int _number;
    private readonly ShellTerminal _terminal;
    private readonly LoginFlow _login;
    private readonly InteractiveShell _shell;
    private readonly DesktopScreen? _desktop;

    /// <param name="runtime">The running system.</param>
    /// <param name="number">1 is Alt+F1.</param>
    /// <param name="desktop">The desktop, if this console can show it.</param>
    public ShellConsole(SystemRuntime runtime, int number, DesktopScreen? desktop = null)
    {
        _desktop = desktop;
        _runtime = runtime;
        _number = number;

        // Every console has its own screen object, because it keeps the keys that were typed ahead.
        var screen = new ConsoleScreen();
        _terminal = new ShellTerminal(new ConsoleWriter(ConsoleColor.Gray), new ConsoleWriter(ConsoleColor.Red), new ScreenPrompt(screen, runtime.Keyboard))
        {
            Screen = screen,
            IsInterrupted = screen.TakeInterrupt,
        };
        _login = new LoginFlow(runtime.System, _terminal);
        _shell = new InteractiveShell(runtime.Interpreter, runtime.Commands, runtime.System.Files, _terminal, screen, ConsoleScreen.WritePrompt);
    }

    /// <summary>Does not return.</summary>
    public void Run()
    {
        if (_desktop is { } desktop && _runtime.System.Settings.StartsDesktop)
        {
            // It has its own login and does not end. If it fails, there is still the shell.
            Guard(() => desktop.Run(session: null));
            ShowBanner();
        }

        while (true)
        {
            Guard(LogIn);
        }
    }

    private void LogIn()
    {
        if (_login.Run() is not { } session)
        {
            Log("login failed");
            return;
        }

        SessionEntry entry = _runtime.Sessions.Add(session, _number);
        try
        {
            _runtime.Processes.RunHere("shell", session.UserName, ProcessKind.Shell, _ => RunSession(entry), session.End);
        }
        finally
        {
            _runtime.Sessions.Remove(entry);

            // The next user must not read what the last one did.
            ShowBanner();
        }
    }

    private void RunSession(SessionEntry entry)
    {
        ShellSession session = entry.Session;
        Log("session started");
        _shell.Run(
            session,
            static () => { },
            exitCode =>
            {
                if (exitCode is { } code)
                {
                    _runtime.Sessions.CountCommand(entry);

                    // Only the exit code: a command line may contain a password.
                    Log($"command finished with exit code {code}");
                }
            },
            Report);
    }

    /// <summary>The kernel would run on without this console if an exception ended its thread.</summary>
    private void Guard(Action action)
    {
        try
        {
            action();
        }
#pragma warning disable CA1031 // The outermost boundary of the thread.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            Report(exception);
        }
    }

    private void Report(Exception exception)
    {
        Log($"error {exception.GetType().Name}");
        _terminal.Error.WriteLine(exception.Message);
    }

    public static void ShowBanner()
    {
        Console.Clear();
        Console.ForegroundColor = ConsoleColor.Magenta;
        foreach (string line in BootBanner.Render(Console.WindowWidth))
        {
            Console.WriteLine(line);
        }

        Console.ForegroundColor = ConsoleColor.Gray;
        Console.WriteLine();
        Console.WriteLine("Type 'help' for the list of commands.");
        Console.WriteLine();
    }

    /// <summary>tools/Test-Kernel.ps1 waits for these lines.</summary>
    private void Log(string message) => SerialLog.WriteLine($"tty{_number} {message}");
}
