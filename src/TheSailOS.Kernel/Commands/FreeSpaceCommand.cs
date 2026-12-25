using TheSailOS.Core;
using TheSailOS.Core.Shell;
using TheSailOS.Kernel.Storage;

namespace TheSailOS.Kernel.Commands;

internal sealed class FreeSpaceCommand(SailSystem system) : IShellCommand
{
    private const ulong BytesPerMebibyte = 1024 * 1024;

    public string Name => "freespace";

    public IReadOnlyList<string> OtherNames => ["df", "fstype"];

    public string Summary => "Shows the size and the free space of the system volume";

    public string Usage => "freespace";

    public int Execute(CommandContext context)
    {
        (ulong total, ulong free) space;
        lock (system.Store.SyncRoot)
        {
            space = SystemDisk.GetSpace();
        }

        string place = SystemDisk.Current?.Name ?? "memory";
        context.Output.WriteLine($"{place}: FAT, {space.total / BytesPerMebibyte} MiB, {space.free / BytesPerMebibyte} MiB free");
        return ExitCode.Success;
    }
}
