using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class CreateFileCommand(FileService files) : IShellCommand
{
    public string Name => "create";

    public IReadOnlyList<string> OtherNames => ["touch"];

    public string Summary => "Creates empty files; leaves existing ones as they are";

    public string Usage => "create <file...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count == 0)
        {
            return ExitCode.InvalidUsage;
        }

        foreach (string name in context.Arguments)
        {
            files.Append(context.Session.Identity, context.Session.Resolve(name), []);
        }

        return ExitCode.Success;
    }
}
