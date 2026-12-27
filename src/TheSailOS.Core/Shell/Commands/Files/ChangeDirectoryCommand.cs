using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ChangeDirectoryCommand(FileService files) : IShellCommand
{
    public string Name => "cd";

    public string Summary => "Changes the current directory; without arguments goes home";

    public string Usage => "cd [directory]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count > 1)
        {
            return ExitCode.InvalidUsage;
        }

        SailPath directory = context.Session.Resolve(context.Arguments is [var path] ? path : "~");
        context.Session.CurrentDirectory = files.Enter(context.Session.Identity, directory);
        return ExitCode.Success;
    }
}
