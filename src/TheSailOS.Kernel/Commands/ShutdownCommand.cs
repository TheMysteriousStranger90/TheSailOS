using Cosmos.Kernel.System;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Commands;

internal sealed class ShutdownCommand : IShellCommand
{
    public string Name => "shutdown";

    public string Summary => "Turns the computer off";

    public string Usage => "shutdown";

    public int Execute(CommandContext context)
    {
        SystemDisk.Close();
        SerialLog.WriteLine("shutting down");
        Power.Shutdown();
        return ExitCode.Success;
    }
}
