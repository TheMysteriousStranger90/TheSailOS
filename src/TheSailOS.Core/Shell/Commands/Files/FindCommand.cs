using TheSailOS.Core.Shell.Execution;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class FindCommand(FileService files) : IShellCommand
{
    public string Name => "find";

    public string Summary => "Finds files by name, also in the directories below";

    public string Usage => "find [-f files only] [-d directories only] \"<name, * and ? allowed>\" [directory]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "fdr", "", out CommandOptions? options) || options.Operands.Count is < 1 or > 2)
        {
            return ExitCode.InvalidUsage;
        }

        SailPath directory = context.Session.Resolve(options.Operands.Count == 2 ? options.Operands[1] : ".");
        bool isFound = false;
        foreach ((FileEntry entry, _) in DirectoryWalk.Enumerate(files, context.Session.Identity, directory, context.Terminal.ThrowIfInterrupted))
        {
            bool isWanted = entry.IsDirectory ? !options.Has('f') : !options.Has('d');
            if (isWanted && FileNamePattern.IsMatch(entry.Name, options.Operands[0]))
            {
                context.Output.WriteLine(entry.Path);
                isFound = true;
            }
        }

        return isFound ? ExitCode.Success : ExitCode.Failure;
    }
}
