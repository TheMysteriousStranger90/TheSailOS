using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class WordCountCommand(FileService files) : IShellCommand
{
    public string Name => "wc";

    public string Summary => "Counts lines, words and characters";

    public string Usage => "wc [-l lines] [-w words] [-c characters] [file...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "lwc", "", out CommandOptions? options)
            || TextSource.Read(context, files, options.Operands) is not { Count: > 0 } sources)
        {
            return ExitCode.InvalidUsage;
        }

        bool isAll = !options.Has('l') && !options.Has('w') && !options.Has('c');
        foreach (TextSource source in sources)
        {
            var counts = new List<int>();
            if (isAll || options.Has('l'))
            {
                counts.Add(source.Lines.Count());
            }

            if (isAll || options.Has('w'))
            {
                counts.Add(source.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length);
            }

            if (isAll || options.Has('c'))
            {
                counts.Add(source.Text.Length);
            }

            context.Output.WriteLine($"{string.Join(' ', counts)} {source.Name}".TrimEnd());
        }

        return ExitCode.Success;
    }
}
