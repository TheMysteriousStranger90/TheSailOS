using TheSailOS.Core.Processes;
using TheSailOS.Core.Scheduling;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class UptimeCommand(ISystemProbe probe) : IShellCommand
{
    public string Name => "uptime";

    public string Summary => "Shows how long the system has been running";

    public string Usage => "uptime";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Output.WriteLine(TimeText.Format(probe.Uptime));
        return ExitCode.Success;
    }
}
