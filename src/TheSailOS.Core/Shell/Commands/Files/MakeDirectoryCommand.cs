using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class MakeDirectoryCommand(FileService files) : IShellCommand
{
    public string Name => "mkdir";

    public string Summary => "Creates a directory";

    public string Usage => "mkdir <directory>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var path])
        {
            return ExitCode.InvalidUsage;
        }

        files.CreateDirectory(context.Session.Identity, context.Session.Resolve(path));
        return ExitCode.Success;
    }
}
