using TheSailOS.Core;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Commands;
using TheSailOS.Kernel.Commands;
using Sys = Cosmos.Kernel.System;

namespace TheSailOS.Kernel;

/// <summary>Entry point: shows the banner, registers the commands and feeds the console input to the shell.</summary>
public sealed class SailKernel : Sys.Kernel
{
    private static readonly ConsoleWriter s_output = new(ConsoleColor.Gray);
    private static readonly ConsoleWriter s_error = new(ConsoleColor.Red);
    private readonly CommandRegistry _commands = new();
    private CommandInterpreter? _interpreter;

    protected override void BeforeRun()
    {
        RegisterCommands();
        _interpreter = new CommandInterpreter(_commands);

        Console.Clear();
        ShowBanner();

        // tools/Test-Kernel.ps1 waits for this line.
        SerialLog.WriteLine($"{ProductInfo.Name} {ProductInfo.Version} ready");
    }

    protected override void Run()
    {
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.Write("sail> ");
        Console.ForegroundColor = ConsoleColor.White;
        string? line = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(line) || _interpreter is null)
        {
            return;
        }

        int exitCode = _interpreter.Execute(line, s_output, s_error);

        // Only the exit code: a command line may contain a password.
        SerialLog.WriteLine($"command finished with exit code {exitCode}");
    }

    private void RegisterCommands()
    {
        _commands.Register(new HelpCommand(_commands));
        _commands.Register(new AboutCommand());
        _commands.Register(new EchoCommand());
        _commands.Register(new ClearCommand());
        _commands.Register(new MemoryCommand());
        _commands.Register(new DesktopCommand());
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
