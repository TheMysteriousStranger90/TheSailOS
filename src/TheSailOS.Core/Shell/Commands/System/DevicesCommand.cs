using TheSailOS.Core.Processes;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class DevicesCommand(ISystemProbe probe) : IShellCommand
{
    public string Name => "devices";

    public string Summary => "Shows the hardware and which driver takes care of it";

    public string Usage => "devices [-a], -a also shows parts of the mainboard that need no driver";

    public IReadOnlyList<string> OtherNames => ["lspci", "lsusb"];

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Arguments is not ([] or ["-a"]))
        {
            return ExitCode.InvalidUsage;
        }

        foreach (DeviceEntry device in probe.GetDevices().Where(device => context.Arguments.Count > 0 || device.State == DeviceState.Works || device.IsMissed))
        {
            string state = device.State switch
            {
                DeviceState.Works => device.Driver ?? "",
                DeviceState.Refused => $"refused by {device.Driver}: {device.Reason}",
                _ => "no driver",
            };
            context.Output.WriteLine($"{device.Path,-24} {device.Kind,-8} {$"{device.Maker} {device.Id}".Trim(),-20} {state}".TrimEnd());
        }

        return ExitCode.Success;
    }
}
