namespace TheSailOS.Core.Shell.Commands;

public sealed class LicensesCommand : IShellCommand
{
    public string Name => "licenses";

    public string Summary => "Shows the license of the system and those of everything in it";

    public string Usage => "licenses, best as licenses | more";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (string line in Licenses.ReadLines())
        {
            context.Terminal.ThrowIfInterrupted();
            context.Output.WriteLine(line);
        }

        return ExitCode.Success;
    }
}
