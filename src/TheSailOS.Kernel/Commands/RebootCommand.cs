using Cosmos.Kernel.System;
using TheSailOS.Core.Shell;

namespace TheSailOS.Kernel.Commands;

internal sealed class RebootCommand : IShellCommand
{
    public string Name => "reboot";

    public string Summary => "Restarts the computer";

    public string Usage => "reboot";

    public int Execute(CommandContext context)
    {
        SerialLog.WriteLine("rebooting");
        Power.Reboot();
        return ExitCode.Success;
    }
}
