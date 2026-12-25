using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Commands;

/// <summary>The only command that erases a disk.</summary>
internal sealed class SetupDiskCommand(SailSystem system) : IShellCommand
{
    public string Name => "setupdisk";

    public IReadOnlyList<string> OtherNames => ["format", "partition"];

    public string Summary => "Erases a disk and prepares it for TheSailOS";

    public string Usage => "setupdisk <disk>, for example setupdisk sata0; 'disks' lists them";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        if (context.Arguments is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        if (StorageManager.Devices.FirstOrDefault(device => device.Name == name) is not { } disk)
        {
            context.Error.WriteLine($"{Name}: there is no disk '{name}'");
            return ExitCode.Failure;
        }

        if (SystemDisk.FindProblem(disk) is { } problem)
        {
            context.Error.WriteLine($"{Name}: {name} cannot be used, {problem}");
            return ExitCode.Failure;
        }

        context.Output.WriteLine($"This erases everything on {name}, {StorageManager.GetPartitions(disk).Count} partition(s). It cannot be undone.");
        if (context.Terminal.Prompt.ReadLine($"Type {name} to continue: ").Trim() != name)
        {
            context.Output.WriteLine("Nothing was changed.");
            return ExitCode.Failure;
        }

        lock (system.Store.SyncRoot)
        {
            SystemDisk.SetUp(disk);
        }

        system.Log.Write(EventLevel.Warning, context.Session.UserName, $"Disk {name} erased and set up");
        context.Output.WriteLine($"{name} is ready. Restart with 'reboot' to use it.");
        return ExitCode.Success;
    }
}
