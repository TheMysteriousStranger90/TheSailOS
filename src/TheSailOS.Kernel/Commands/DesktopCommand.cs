using Cosmos.Kernel.System.Sessions;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Graphics;

namespace TheSailOS.Kernel.Commands;

/// <summary>Goes to the desktop, and starts it if it does not run yet.</summary>
internal sealed class DesktopCommand(DesktopScreen desktop) : IShellCommand
{
    public string Name => "desktop";

    public bool RequiresScreen => true;

    public string Summary => "Goes to the graphical desktop";

    public string Usage => "desktop";

    public int Execute(CommandContext context)
    {
        if (context.Arguments.Count > 0)
        {
            return ExitCode.InvalidUsage;
        }

        if (desktop.IsRunning)
        {
            SessionManager.Switch(DesktopScreen.Console);
            return ExitCode.Success;
        }

        // The threads of the other consoles have a stack too small for Avalonia.
        if (!ReferenceEquals(SessionManager.Current, SessionManager.Primary))
        {
            context.Error.WriteLine($"{Name}: the desktop starts on the first console only (Alt+F1)");
            return ExitCode.Failure;
        }

        desktop.Run(context.Session);
        Console.Clear();
        return ExitCode.Success;
    }
}
