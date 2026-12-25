using TheSailOS.Core;
using TheSailOS.Core.Shell;

namespace TheSailOS.Kernel.Commands;

internal sealed class RebootCommand(IPowerControl power) : IShellCommand
{
    public string Name => "reboot";

    public string Summary => "Restarts the computer";

    public string Usage => "reboot";

    public int Execute(CommandContext context)
    {
        power.Restart();
        return ExitCode.Success;
    }
}
