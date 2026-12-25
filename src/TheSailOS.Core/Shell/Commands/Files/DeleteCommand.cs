using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class DeleteCommand(FileService files) : IShellCommand
{
    public string Name => "delete";

    public IReadOnlyList<string> OtherNames => ["rm", "del", "rmdir"];

    public string Summary => "Deletes files, or directories with everything in them";

    public string Usage => "delete [-f without asking] <path...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "fr", "", out CommandOptions? options) || options.Operands.Count == 0)
        {
            return ExitCode.InvalidUsage;
        }

        // Look at everything first: a mistake in the last name must not be noticed after the first was deleted.
        ShellSession session = context.Session;
        FileEntry[] entries = [.. options.Operands.Select(path => files.GetDeletable(session.Identity, session.Resolve(path)))];
        foreach (FileEntry entry in entries)
        {
            if (entry.IsDirectory && !options.Has('f') && !context.Terminal.Confirm($"Delete {entry.Path} and everything in it?"))
            {
                context.Output.WriteLine($"{entry.Path} was not deleted.");
                return ExitCode.Failure;
            }

            files.Delete(session.Identity, entry.Path);
        }

        return ExitCode.Success;
    }
}
