using TheSailOS.Core.Shell.Commands.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ReadCommand(FileService files) : IShellCommand
{
    public string Name => "read";

    public IReadOnlyList<string> OtherNames => ["cat", "type"];

    public string Summary => "Shows text files, or passes on piped text";

    public string Usage => "read [file...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IReadOnlyList<TextSource> sources = TextSource.Read(context, files, context.Arguments);
        if (sources.Count == 0)
        {
            return ExitCode.InvalidUsage;
        }

        string text = string.Concat(sources.Select(source => source.Text));
        context.Output.Write(text);
        if (context.Terminal.IsInteractive && text.Length > 0 && !text.EndsWith('\n'))
        {
            context.Output.WriteLine();
        }

        return ExitCode.Success;
    }
}
