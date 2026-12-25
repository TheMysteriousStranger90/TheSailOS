using TheSailOS.Core.Shell;

namespace TheSailOS.Kernel.Commands;

internal sealed class ClearCommand : IShellCommand
{
    public string Name => "clear";

    public IReadOnlyList<string> OtherNames => ["cls"];

    public bool RequiresScreen => true;

    public string Summary => "Clears the screen";

    public string Usage => "clear";

    public int Execute(CommandContext context)
    {
        Console.Clear();
        return ExitCode.Success;
    }
}
