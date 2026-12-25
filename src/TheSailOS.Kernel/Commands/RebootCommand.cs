using Cosmos.Kernel.System;
using TheSailOS.Core;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Commands;

internal sealed class RebootCommand(SailSystem system) : IShellCommand
{
    public string Name => "reboot";

    public string Summary => "Restarts the computer";

    public string Usage => "reboot";

    public int Execute(CommandContext context)
    {
        SystemDisk.Close(system);
        SerialLog.WriteLine("rebooting");
        Power.Reboot();
        return ExitCode.Success;
    }
}
