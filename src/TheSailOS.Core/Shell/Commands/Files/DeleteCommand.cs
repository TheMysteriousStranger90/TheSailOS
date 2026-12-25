using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class DeleteCommand(FileService files) : IShellCommand
{
    public string Name => "delete";

    public string Summary => "Deletes a file, or a directory with everything in it";

    public string Usage => "delete <path>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var text])
        {
            return ExitCode.InvalidUsage;
        }

        SailPath path = context.Session.Resolve(text);
        FileEntry entry = files.GetDeletable(context.Session.Identity, path);
        if (entry.IsDirectory && !context.Terminal.Confirm($"Delete {entry.Path} and everything in it?"))
        {
            context.Output.WriteLine("Nothing was deleted.");
            return ExitCode.Failure;
        }

        files.Delete(context.Session.Identity, path);
        return ExitCode.Success;
    }
}
