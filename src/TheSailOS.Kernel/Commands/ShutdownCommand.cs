using TheSailOS.Core;
using TheSailOS.Core.Shell;

namespace TheSailOS.Kernel.Commands;

internal sealed class ShutdownCommand(IPowerControl power) : IShellCommand
{
    public string Name => "shutdown";

    public string Summary => "Turns the computer off";

    public string Usage => "shutdown";

    public bool RequiresPresence => true;

    public int Execute(CommandContext context)
    {
        if (context.Arguments.Count > 0)
        {
            return ExitCode.InvalidUsage;
        }

        power.Shutdown();
        return ExitCode.Success;
    }
}
