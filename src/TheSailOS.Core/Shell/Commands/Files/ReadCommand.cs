using System.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ReadCommand(FileService files) : IShellCommand
{
    public string Name => "read";

    public string Summary => "Shows a text file";

    public string Usage => "read <file>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var path])
        {
            return ExitCode.InvalidUsage;
        }

        byte[] contents = files.ReadAllBytes(context.Session.Identity, context.Session.Resolve(path));
        if (contents.Contains((byte)0))
        {
            context.Error.WriteLine("read: this is not a text file");
            return ExitCode.Failure;
        }

        context.Output.WriteLine(Encoding.UTF8.GetString(contents).TrimEnd('\n'));
        return ExitCode.Success;
    }
}
