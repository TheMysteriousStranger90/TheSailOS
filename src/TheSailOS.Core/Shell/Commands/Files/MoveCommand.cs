using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class MoveCommand(FileService files) : IShellCommand
{
    public string Name => "move";

    public string Summary => "Moves or renames a file or directory";

    public string Usage => "move <source> <destination>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var source, var destination])
        {
            return ExitCode.InvalidUsage;
        }

        ShellSession session = context.Session;
        SailPath result = files.Move(session.Identity, session.Resolve(source), session.Resolve(destination));
        context.Output.WriteLine(result);
        return ExitCode.Success;
    }
}
