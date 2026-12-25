using System.Text.RegularExpressions;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class SearchCommand(FileService files) : IShellCommand
{
    public string Name => "grep";

    public string Summary => "Finds lines that contain a text or match a pattern";

    public string Usage => "grep [-i any case] [-v other lines] [-n line numbers] [-c count] [-F plain text] <pattern> [file...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "ivncF", "", out CommandOptions? options)
            || options.Operands is not { Count: > 0 } operands
            || TextSource.Read(context, files, [.. operands.Skip(1)]) is not { Count: > 0 } sources)
        {
            return ExitCode.InvalidUsage;
        }

        // Without backtracking no pattern can take forever.
        RegexOptions regexOptions = RegexOptions.CultureInvariant | RegexOptions.NonBacktracking
            | (options.Has('i') ? RegexOptions.IgnoreCase : RegexOptions.None);
        var regex = new Regex(options.Has('F') ? Regex.Escape(operands[0]) : operands[0], regexOptions);

        bool isFound = false;
        foreach (TextSource source in sources)
        {
            context.Terminal.ThrowIfInterrupted();
            string prefix = sources.Count > 1 ? source.Name + ":" : "";
            int number = 0;
            int count = 0;
            foreach (string line in source.Lines)
            {
                number++;
                if (regex.IsMatch(line) == options.Has('v'))
                {
                    continue;
                }

                count++;
                if (!options.Has('c'))
                {
                    context.Output.WriteLine($"{prefix}{(options.Has('n') ? $"{number}:" : "")}{line}");
                }
            }

            isFound |= count > 0;
            if (options.Has('c'))
            {
                context.Output.WriteLine($"{prefix}{count}");
            }
        }

        return isFound ? ExitCode.Success : ExitCode.Failure;
    }
}
