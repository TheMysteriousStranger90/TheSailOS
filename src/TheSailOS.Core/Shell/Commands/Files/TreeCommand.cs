using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class TreeCommand(FileService files) : IShellCommand
{
    public string Name => "tree";

    public string Summary => "Shows a directory with everything below it";

    public string Usage => "tree [directory]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count > 1)
        {
            return ExitCode.InvalidUsage;
        }

        SailPath directory = context.Session.Resolve(context.Arguments.ElementAtOrDefault(0) ?? ".");
        context.Output.WriteLine(directory);

        // What is in a hidden directory is hidden too.
        int hiddenDepth = int.MaxValue;
        foreach ((FileEntry entry, int depth) in DirectoryWalk.Enumerate(files, context.Session.Identity, directory, context.Terminal.ThrowIfInterrupted))
        {
            if (depth > hiddenDepth)
            {
                continue;
            }

            hiddenDepth = entry is { IsHidden: true, IsDirectory: true } ? depth : int.MaxValue;
            if (!entry.IsHidden)
            {
                context.Output.WriteLine($"{new string(' ', 2 * (depth + 1))}{entry.Name}{(entry.IsDirectory ? "/" : "")}");
            }
        }

        return ExitCode.Success;
    }
}
