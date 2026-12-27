namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class UnsetVariableCommand : IShellCommand
{
    public string Name => "unset";

    public string Summary => "Removes variables";

    public string Usage => "unset <name...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (string name in context.Arguments)
        {
            context.Session.Variables.Remove(name);
        }

        return context.Arguments.Count == 0 ? ExitCode.InvalidUsage : ExitCode.Success;
    }
}
