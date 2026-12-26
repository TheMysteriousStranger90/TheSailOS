using TheSailOS.Core.Logging;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.System;

/// <summary>Erases a disk. The desktop does the same in the application for disks.</summary>
public sealed class SetupDiskCommand(SystemRuntime runtime) : IShellCommand
{
    public string Name => "setupdisk";

    public IReadOnlyList<string> OtherNames => ["format", "partition"];

    public string Summary => "Erases a disk and prepares it for TheSailOS";

    public string Usage => "setupdisk <disk>, for example setupdisk sata0; 'disks' lists them";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        string? problem;
        int partitions;
        lock (runtime.System.Store.SyncRoot)
        {
            problem = runtime.Disks.FindProblem(name);
            partitions = runtime.Disks.GetDisks().FirstOrDefault(disk => disk.Name == name)?.Partitions.Count ?? 0;
        }

        if (problem is not null)
        {
            context.Error.WriteLine($"{Name}: {name} cannot be used, {problem}");
            return ExitCode.Failure;
        }

        context.Output.WriteLine($"This erases everything on {name}, {partitions} partition(s). It cannot be undone.");
        if (context.Terminal.Prompt.ReadLine($"Type {name} to continue: ").Trim() != name)
        {
            context.Output.WriteLine("Nothing was changed.");
            return ExitCode.Failure;
        }

        runtime.SetUpDisk(context.Session.UserName, name);
        context.Output.WriteLine($"{name} is ready. Restart with 'reboot' to use it.");
        return ExitCode.Success;
    }
}
