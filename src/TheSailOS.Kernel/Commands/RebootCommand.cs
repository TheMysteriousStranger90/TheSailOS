using TheSailOS.Core;
using TheSailOS.Core.Shell;

namespace TheSailOS.Kernel.Commands;

internal sealed class RebootCommand(IPowerControl power) : IShellCommand
{
    public string Name => "reboot";

    public string Summary => "Restarts the computer";

    public string Usage => "reboot";

    public bool RequiresPresence => true;

    public int Execute(CommandContext context)
    {
        if (context.Arguments.Count > 0)
        {
            return ExitCode.InvalidUsage;
        }

        power.Restart();
        return ExitCode.Success;
    }
}
