using TheSailOS.Core.Shell.Syntax;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class SetVariableCommand : IShellCommand
{
    public string Name => "set";

    public string Summary => "Shows the variables or sets one";

    public string Usage => "set, or set <name> <value...>; the short form is name=value";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Dictionary<string, string> variables = context.Session.Variables;
        if (context.Arguments.Count == 0)
        {
            foreach ((string name, string value) in variables.OrderBy(variable => variable.Key, StringComparer.Ordinal))
            {
                context.Output.WriteLine($"{name}={value}");
            }

            return ExitCode.Success;
        }

        if (context.Arguments.Count < 2 || !ShellParser.IsName(context.Arguments[0]))
        {
            return ExitCode.InvalidUsage;
        }

        variables[context.Arguments[0]] = string.Join(' ', context.Arguments.Skip(1));
        return ExitCode.Success;
    }
}
