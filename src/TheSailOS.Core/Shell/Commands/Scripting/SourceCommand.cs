namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class SourceCommand(CommandInterpreter interpreter) : IShellCommand
{
    public string Name => "source";

    public string Summary => "Runs a script as if you typed it, so it can change your variables and directory";

    public string Usage => "source <script> [arguments...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Arguments.Count == 0
            ? ExitCode.InvalidUsage
            : interpreter.RunHere(
                context.Arguments[0], [.. context.Arguments.Skip(1)], context.Terminal, context.Session, context.Frame);
    }
}
