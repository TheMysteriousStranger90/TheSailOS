using System.Buffers;
using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class SortCommand(FileService files) : IShellCommand
{
    private static readonly SearchValues<char> s_numberCharacters = SearchValues.Create("+-.0123456789");

    public string Name => "sort";

    public string Summary => "Sorts lines";

    public string Usage => "sort [-r reverse] [-n as numbers] [-u once] [file...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "rnu", "", out CommandOptions? options)
            || TextSource.Read(context, files, options.Operands) is not { Count: > 0 } sources)
        {
            return ExitCode.InvalidUsage;
        }

        IEnumerable<string> lines = sources.SelectMany(source => source.Lines);
        if (options.Has('u'))
        {
            lines = lines.Distinct(StringComparer.Ordinal);
        }

        IOrderedEnumerable<string> sorted = options.Has('n')
            ? lines.OrderBy(NumberAtStart).ThenBy(line => line, StringComparer.Ordinal)
            : lines.OrderBy(line => line, StringComparer.OrdinalIgnoreCase).ThenBy(line => line, StringComparer.Ordinal);
        foreach (string line in options.Has('r') ? sorted.Reverse() : sorted)
        {
            context.Output.WriteLine(line);
        }

        return ExitCode.Success;
    }

    private static double NumberAtStart(string line)
    {
        ReadOnlySpan<char> text = line.AsSpan().TrimStart();
        int end = text.IndexOfAnyExcept(s_numberCharacters);
        return double.TryParse(end < 0 ? text : text[..end], NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;
    }
}
