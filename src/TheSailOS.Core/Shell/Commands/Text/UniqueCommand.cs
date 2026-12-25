using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class UniqueCommand(FileService files) : IShellCommand
{
    public string Name => "uniq";

    public string Summary => "Leaves out lines that repeat the one before";

    public string Usage => "uniq [-c count them] [file]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "c", "", out CommandOptions? options)
            || TextSource.Read(context, files, options.Operands) is not { Count: > 0 } sources)
        {
            return ExitCode.InvalidUsage;
        }

        string? previous = null;
        int count = 0;
        void Print()
        {
            if (previous is not null)
            {
                context.Output.WriteLine(options.Has('c') ? $"{count,6} {previous}" : previous);
            }
        }

        foreach (string line in sources.SelectMany(source => source.Lines))
        {
            if (line == previous)
            {
                count++;
                continue;
            }

            Print();
            previous = line;
            count = 1;
        }

        Print();
        return ExitCode.Success;
    }
}
