using System.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class WriteCommand(FileService files) : IShellCommand
{
    public string Name => "write";

    public string Summary => "Replaces the contents of a file with one line of text";

    public string Usage => "write <file> [text...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count == 0)
        {
            return ExitCode.InvalidUsage;
        }

        string text = context.Arguments.Count == 1 ? "" : string.Join(' ', context.Arguments.Skip(1)) + "\n";
        files.WriteAllBytes(context.Session.Identity, context.Session.Resolve(context.Arguments[0]), Encoding.UTF8.GetBytes(text));
        return ExitCode.Success;
    }
}
