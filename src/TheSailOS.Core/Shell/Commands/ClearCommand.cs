namespace TheSailOS.Core.Shell.Commands;

public sealed class ClearCommand : IShellCommand
{
    public string Name => "clear";

    public IReadOnlyList<string> OtherNames => ["cls"];

    public bool RequiresScreen => true;

    public string Summary => "Clears the screen";

    public string Usage => "clear";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Screen.Clear();
        return ExitCode.Success;
    }
}
