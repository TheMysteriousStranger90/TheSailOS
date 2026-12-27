using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class TailCommand(FileService files) : IShellCommand
{
    public string Name => "tail";

    public string Summary => "Shows the last lines";

    public string Usage => "tail [-n number, or -number; 10 by default] [file...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(CommandOptions.ExpandCount(context.Arguments), "", "n", out CommandOptions? options)
            || !options.TryGetCount('n', 10, out int count)
            || TextSource.Read(context, files, options.Operands) is not { Count: > 0 } sources)
        {
            return ExitCode.InvalidUsage;
        }

        foreach (TextSource source in sources)
        {
            if (sources.Count > 1)
            {
                context.Output.WriteLine($"--- {source.Name}");
            }

            foreach (string line in source.Lines.TakeLast(count))
            {
                context.Output.WriteLine(line);
            }
        }

        return ExitCode.Success;
    }
}
