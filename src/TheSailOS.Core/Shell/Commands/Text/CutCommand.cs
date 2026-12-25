using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class CutCommand(FileService files) : IShellCommand
{
    public string Name => "cut";

    public string Summary => "Takes one or more fields out of each line";

    public string Usage => "cut -f <numbers such as 1,3> [-d separator, a tab by default] [file...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "", "fd", out CommandOptions? options)
            || options.Get('f') is not { } list
            || !TryParseFields(list, out List<int> fields)
            || (options.Get('d') ?? "\t") is not { Length: > 0 } separator
            || TextSource.Read(context, files, options.Operands) is not { Count: > 0 } sources)
        {
            return ExitCode.InvalidUsage;
        }

        foreach (string line in sources.SelectMany(source => source.Lines))
        {
            string[] parts = line.Split(separator);
            context.Output.WriteLine(string.Join(separator, fields.Where(field => field <= parts.Length).Select(field => parts[field - 1])));
        }

        return ExitCode.Success;
    }

    private static bool TryParseFields(string text, out List<int> fields)
    {
        fields = [];
        foreach (string number in text.Split(','))
        {
            if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int field) || field == 0)
            {
                return false;
            }

            fields.Add(field);
        }

        return true;
    }
}
