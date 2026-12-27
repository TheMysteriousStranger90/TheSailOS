using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class RenameCommand(FileService files) : IShellCommand
{
    public string Name => "rename";

    public IReadOnlyList<string> OtherNames => ["renamedir"];

    public string Summary => "Gives a file or directory another name in the same place";

    public string Usage => "rename <path> <new name>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var path, var name] || name.Contains('/', StringComparison.Ordinal))
        {
            return ExitCode.InvalidUsage;
        }

        SailPath source = context.Session.Resolve(path);
        files.Move(context.Session.Identity, source, source.Parent.Combine(name));
        return ExitCode.Success;
    }
}
