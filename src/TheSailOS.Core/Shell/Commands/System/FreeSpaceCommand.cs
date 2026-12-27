using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class FreeSpaceCommand(SystemRuntime runtime) : IShellCommand
{
    private const ulong BytesPerMebibyte = 1024 * 1024;

    public string Name => "freespace";

    public IReadOnlyList<string> OtherNames => ["df", "fstype"];

    public string Summary => "Shows the size and the free space of the system volume";

    public string Usage => "freespace";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        VolumeSpace space = runtime.Space.Count();
        context.Output.WriteLine(
            $"{space.Partition ?? "memory"}: FAT, {space.Total / BytesPerMebibyte} MiB, {space.Free / BytesPerMebibyte} MiB free");
        return ExitCode.Success;
    }
}
