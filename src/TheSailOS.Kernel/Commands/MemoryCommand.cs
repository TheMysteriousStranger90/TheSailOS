using Cosmos.Kernel.System.Diagnostics;
using TheSailOS.Core.Shell;

namespace TheSailOS.Kernel.Commands;

internal sealed class MemoryCommand : IShellCommand
{
    private const ulong BytesPerMebibyte = 1024 * 1024;

    public string Name => "memory";

    public string Summary => "Shows memory usage";

    public string Usage => "memory";

    public int Execute(CommandContext context)
    {
        ulong total = MemoryDiagnostics.TotalPages * MemoryDiagnostics.PageSizeBytes / BytesPerMebibyte;
        ulong free = MemoryDiagnostics.FreePages * MemoryDiagnostics.PageSizeBytes / BytesPerMebibyte;

        context.Output.WriteLine($"Total: {total} MiB");
        context.Output.WriteLine($"Used:  {total - free} MiB");
        context.Output.WriteLine($"Free:  {free} MiB");
        context.Output.WriteLine($"Garbage collections: {MemoryDiagnostics.TotalCollections}");
        return ExitCode.Success;
    }
}
