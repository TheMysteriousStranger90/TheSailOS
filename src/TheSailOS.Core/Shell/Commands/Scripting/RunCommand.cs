namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class RunCommand(CommandInterpreter interpreter) : IShellCommand
{
    public string Name => "run";

    public IReadOnlyList<string> OtherNames => ["sh"];

    public string Summary => "Runs a script; after 'chmod +x' its path alone is enough";

    public string Usage => "run <script> [arguments...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Arguments.Count == 0
            ? ExitCode.InvalidUsage
            : interpreter.RunScript(
                context.Arguments[0], [.. context.Arguments.Skip(1)], context.Terminal, context.Session, context.Frame, mustBeExecutable: false);
    }
}
