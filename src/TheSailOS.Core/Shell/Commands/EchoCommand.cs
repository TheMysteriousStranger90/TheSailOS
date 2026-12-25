namespace TheSailOS.Core.Shell.Commands;

public sealed class EchoCommand : IShellCommand
{
    public string Name => "echo";

    public string Summary => "Prints its arguments";

    public string Usage => "echo [text...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Output.WriteLine(string.Join(' ', context.Arguments));
        return ExitCode.Success;
    }
}
