using TheSailOS.Core.Shell.Syntax;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class AskCommand : IShellCommand
{
    public string Name => "ask";

    public string Summary => "Reads a line into a variable, from the user or from a pipe";

    public string Usage => "ask <variable> [question...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count == 0 || !ShellParser.IsName(context.Arguments[0]))
        {
            return ExitCode.InvalidUsage;
        }

        string question = context.Arguments.Count > 1 ? string.Join(' ', context.Arguments.Skip(1)) + " " : "? ";
        string? line = context.Input is null ? context.Terminal.Prompt.ReadLine(question) : context.Input.ReadLine();
        context.Session.Variables[context.Arguments[0]] = line ?? "";
        return line is null ? ExitCode.Failure : ExitCode.Success;
    }
}
