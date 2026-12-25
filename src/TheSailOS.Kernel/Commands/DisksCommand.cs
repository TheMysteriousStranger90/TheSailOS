using Cosmos.Kernel.HAL.Devices.Storage;
using Cosmos.Kernel.System.Storage;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Commands;

internal sealed class DisksCommand : IShellCommand
{
    private const ulong BytesPerMebibyte = 1024 * 1024;

    public string Name => "disks";

    public string Summary => "Lists the disks and their partitions";

    public string Usage => "disks";

    public int Execute(CommandContext context)
    {
        foreach (IBlockDevice disk in StorageManager.Devices)
        {
            context.Output.WriteLine($"{disk.Name,-10} {SizeOf(disk),8} MiB");
            foreach (Partition partition in StorageManager.GetPartitions(disk))
            {
                string use = ReferenceEquals(partition, SystemDisk.Current) ? "  running system"
                    : SystemDisk.IsSystemVolume(partition) ? "  another TheSailOS"
                    : "";
                context.Output.WriteLine($"  {partition.Name,-8} {SizeOf(partition),8} MiB{use}");
            }
        }

        if (SystemDisk.Current is null)
        {
            context.Output.WriteLine("The system runs from memory.");
        }

        return ExitCode.Success;
    }

    private static ulong SizeOf(IBlockDevice device) => device.BlockCount * device.BlockSize / BytesPerMebibyte;
}
