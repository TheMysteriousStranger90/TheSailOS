using TheSailOS.Core;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Commands.Text;
using TheSailOS.Kernel.Commands;
using TheSailOS.Kernel.Storage;
using Sys = Cosmos.Kernel.System;

namespace TheSailOS.Kernel;

/// <summary>Entry point: opens the system volume, lets a user log in and feeds the console input to the shell.</summary>
public sealed class SailKernel : Sys.Kernel
{
    /// <summary>The desktop runs on this thread too. A stack has no guard at its end, so there is plenty of room.</summary>
    private const int ShellStackSize = 4 * 1024 * 1024;

    private static readonly ConsoleScreen s_screen = new();
    private static readonly ShellTerminal s_terminal = new(
        new ConsoleWriter(ConsoleColor.Gray), new ConsoleWriter(ConsoleColor.Red), new ConsolePrompt(s_screen))
    {
        IsInterrupted = s_screen.TakeInterrupt,
    };

    private readonly CommandRegistry _commands = new();

    protected override void BeforeRun()
    {
        Console.Clear();
        ShowBanner();

        SailSystem system = SystemDisk.Open(s_terminal.Error);
        CommandInterpreter interpreter = RegisterCommands(system);
        var login = new LoginFlow(system, s_terminal);
        var shell = new InteractiveShell(interpreter, _commands, system.Files, s_terminal, s_screen, ConsoleScreen.WritePrompt);

        // tools/Test-Kernel.ps1 waits for this line.
        SerialLog.WriteLine($"{ProductInfo.Name} {ProductInfo.Version} ready, {(system.IsLive ? "live" : system.NeedsSetup ? "new" : "installed")}");

        // The main thread of Cosmos is the idle thread: it gets no time while any other thread works, so with the
        // shell on it a background job would stop the keyboard.
        new Thread(() => RunShell(login, shell), ShellStackSize).Start();
    }

    protected override void Run() => Thread.Sleep(Timeout.Infinite);

    private static void RunShell(LoginFlow login, InteractiveShell shell)
    {
        ShellSession? session = null;
        while (true)
        {
            try
            {
                if (session is not { IsActive: true })
                {
                    session = login.Run();
                    if (session is not null)
                    {
                        shell.Start(session);
                    }

                    SerialLog.WriteLine(session is null ? "login failed" : "session started");
                }
                else if (shell.RunOne(session) is { } exitCode)
                {
                    // Only the exit code: a command line may contain a password.
                    SerialLog.WriteLine($"command finished with exit code {exitCode}");
                }
            }
#pragma warning disable CA1031 // The end of the thread: without it the kernel would run on without a shell.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                SerialLog.WriteLine($"shell error {exception.GetType().Name}");
                s_terminal.Error.WriteLine(exception.Message);
            }
        }
    }

    private CommandInterpreter RegisterCommands(SailSystem system)
    {
        CommandInterpreter interpreter = CoreCommands.Register(_commands, system, TimeProvider.System);
        _commands.Register(new MoreCommand(system.Files, s_screen));
        _commands.Register(new ClearCommand());
        _commands.Register(new MemoryCommand());
        _commands.Register(new DesktopCommand());
        _commands.Register(new DisksCommand(system));
        _commands.Register(new SetupDiskCommand(system));
        _commands.Register(new RebootCommand(system));
        _commands.Register(new ShutdownCommand(system));
        return interpreter;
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
