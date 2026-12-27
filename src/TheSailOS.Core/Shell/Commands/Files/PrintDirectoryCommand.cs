namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class PrintDirectoryCommand : IShellCommand
{
    public string Name => "pwd";

    public string Summary => "Prints the current directory";

    public string Usage => "pwd";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Output.WriteLine(context.Session.CurrentDirectory);
        return ExitCode.Success;
    }
}
