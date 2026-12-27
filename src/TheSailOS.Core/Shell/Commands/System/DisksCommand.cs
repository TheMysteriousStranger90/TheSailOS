using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class DisksCommand(SystemRuntime runtime) : IShellCommand
{
    private const ulong BytesPerMebibyte = 1024 * 1024;

    public string Name => "disks";

    public IReadOnlyList<string> OtherNames => ["partinfo", "partman"];

    public string Summary => "Lists the disks and their partitions";

    public string Usage => "disks";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The file systems of Cosmos have no locks of their own.
        IReadOnlyList<DiskInfo> disks;
        lock (runtime.System.Store.SyncRoot)
        {
            disks = runtime.Disks.GetDisks();
        }

        foreach (DiskInfo disk in disks)
        {
            context.Output.WriteLine($"{disk.Name,-10} {disk.Size / BytesPerMebibyte,8} MiB");
            foreach (PartitionInfo partition in disk.Partitions)
            {
                string use = partition.Use switch
                {
                    PartitionUse.RunningSystem => "  running system",
                    PartitionUse.Boot => "  boot loader and kernel",
                    PartitionUse.AnotherSystem => "  another TheSailOS",
                    _ => "",
                };
                context.Output.WriteLine($"  {partition.Name,-8} {partition.Size / BytesPerMebibyte,8} MiB{use}");
            }
        }

        if (runtime.System.IsLive)
        {
            context.Output.WriteLine("The system runs from memory.");
        }

        return ExitCode.Success;
    }
}
