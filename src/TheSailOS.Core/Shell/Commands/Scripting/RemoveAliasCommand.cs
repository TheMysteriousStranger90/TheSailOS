using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class RemoveAliasCommand(FileService files) : IShellCommand
{
    public string Name => "unalias";

    public string Summary => "Removes aliases";

    public string Usage => "unalias <name...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count == 0)
        {
            return ExitCode.InvalidUsage;
        }

        foreach (string name in context.Arguments)
        {
            UserShellFiles.RemoveAlias(files, context.Session, name);
        }

        return ExitCode.Success;
    }
}
