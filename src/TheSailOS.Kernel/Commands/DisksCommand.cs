using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Commands;

internal sealed class DisksCommand(SailSystem system) : IShellCommand
{
    private const ulong BytesPerMebibyte = 1024 * 1024;

    public string Name => "disks";

    public IReadOnlyList<string> OtherNames => ["partinfo", "partman"];

    public string Summary => "Lists the disks and their partitions";

    public string Usage => "disks";

    public int Execute(CommandContext context)
    {
        // The file systems of Cosmos have no locks of their own.
        lock (system.Store.SyncRoot)
        {
            List(context.Output);
        }

        return ExitCode.Success;
    }

    private static void List(TextWriter output)
    {
        foreach (IBlockDevice disk in StorageManager.Devices)
        {
            output.WriteLine($"{disk.Name,-10} {SizeOf(disk),8} MiB");
            foreach (Partition partition in StorageManager.GetPartitions(disk))
            {
                string use = ReferenceEquals(partition, SystemDisk.Current) ? "  running system"
                    : SystemDisk.IsSystemVolume(partition) ? "  another TheSailOS"
                    : "";
                output.WriteLine($"  {partition.Name,-8} {SizeOf(partition),8} MiB{use}");
            }
        }

        if (SystemDisk.Current is null)
        {
            output.WriteLine("The system runs from memory.");
        }
    }

    private static ulong SizeOf(IBlockDevice device) => device.BlockCount * device.BlockSize / BytesPerMebibyte;
}
