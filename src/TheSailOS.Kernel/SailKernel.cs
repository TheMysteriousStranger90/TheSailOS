using TheSailOS.Core;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Commands;
using TheSailOS.Kernel.Storage;
using Sys = Cosmos.Kernel.System;

namespace TheSailOS.Kernel;

/// <summary>Entry point: opens the system volume, lets a user log in and feeds the console input to the shell.</summary>
public sealed class SailKernel : Sys.Kernel
{
    private static readonly ShellTerminal s_terminal = new(
        new ConsoleWriter(ConsoleColor.Gray), new ConsoleWriter(ConsoleColor.Red), new ConsolePrompt());

    private readonly CommandRegistry _commands = new();
    private CommandInterpreter? _interpreter;
    private LoginFlow? _login;
    private ShellSession? _session;

    protected override void BeforeRun()
    {
        Console.Clear();
        ShowBanner();

        SailSystem system = SystemDisk.Open(s_terminal.Error);
        RegisterCommands(system);
        _interpreter = new CommandInterpreter(_commands);
        _login = new LoginFlow(system, s_terminal);

        // tools/Test-Kernel.ps1 waits for this line.
        SerialLog.WriteLine($"{ProductInfo.Name} {ProductInfo.Version} ready, {(system.IsLive ? "live" : system.NeedsSetup ? "new" : "installed")}");
    }

    protected override void Run()
    {
        if (_interpreter is null || _login is null)
        {
            return;
        }

        if (_session is not { IsActive: true })
        {
            _session = _login.Run();
            SerialLog.WriteLine(_session is null ? "login failed" : "session started");
            return;
        }

        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.Write($"{_session.UserName} {_session.DisplayDirectory}> ");
        Console.ForegroundColor = ConsoleColor.White;
        string? line = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        int exitCode = _interpreter.Execute(line, s_terminal, _session);

        // Only the exit code: a command line may contain a password.
        SerialLog.WriteLine($"command finished with exit code {exitCode}");
    }

    private void RegisterCommands(SailSystem system)
    {
        CoreCommands.Register(_commands, system, TimeProvider.System);
        _commands.Register(new ClearCommand());
        _commands.Register(new MemoryCommand());
        _commands.Register(new DesktopCommand());
        _commands.Register(new DisksCommand());
        _commands.Register(new SetupDiskCommand(system));
        _commands.Register(new RebootCommand());
        _commands.Register(new ShutdownCommand());
    }

    private static void ShowBanner()
    {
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
}
