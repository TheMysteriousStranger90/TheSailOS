using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class BackCommand(FileService files) : IShellCommand
{
    public string Name => "back";

    public string Summary => "Goes to the directory above, like 'cd ..'";

    public string Usage => "back";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ShellSession session = context.Session;
        session.CurrentDirectory = files.Enter(session.Identity, session.CurrentDirectory.Parent);
        return ExitCode.Success;
    }
}
