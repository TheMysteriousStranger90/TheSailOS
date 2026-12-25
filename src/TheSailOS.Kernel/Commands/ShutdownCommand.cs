using TheSailOS.Core;
using TheSailOS.Core.Shell;

namespace TheSailOS.Kernel.Commands;

internal sealed class ShutdownCommand(IPowerControl power) : IShellCommand
{
    public string Name => "shutdown";

    public string Summary => "Turns the computer off";

    public string Usage => "shutdown";

    public int Execute(CommandContext context)
    {
        power.Shutdown();
        return ExitCode.Success;
    }
}
