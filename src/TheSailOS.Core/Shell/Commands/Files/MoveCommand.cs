using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class MoveCommand(FileService files, FileTransfers transfers) : IShellCommand
{
    public string Name => "move";

    public IReadOnlyList<string> OtherNames => ["mv"];

    public string Summary => "Moves or renames files or directories";

    public string Usage => "move <source...> <destination>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count < 2)
        {
            return ExitCode.InvalidUsage;
        }

        ShellSession session = context.Session;
        SailPath destination = session.Resolve(context.Arguments[^1]);
        if (context.Arguments.Count > 2)
        {
            // Several things fit only into a directory.
            files.Enter(session.Identity, destination);
        }

        foreach (string source in context.Arguments.SkipLast(1))
        {
            context.Terminal.ThrowIfInterrupted();
            context.Output.WriteLine(transfers.Move(session.Identity, session.Resolve(source), destination, _ => context.Terminal.ThrowIfInterrupted()));
        }

        return ExitCode.Success;
    }
}
