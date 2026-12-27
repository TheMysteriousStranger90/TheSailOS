namespace TheSailOS.Core.Shell.Commands;

public sealed class EchoCommand : IShellCommand
{
    public string Name => "echo";

    public string Summary => "Prints its arguments";

    public string Usage => "echo [-n without a line end] [text...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Arguments is ["-n", ..])
        {
            context.Output.Write(string.Join(' ', context.Arguments.Skip(1)));
        }
        else
        {
            context.Output.WriteLine(string.Join(' ', context.Arguments));
        }

        return ExitCode.Success;
    }
}
