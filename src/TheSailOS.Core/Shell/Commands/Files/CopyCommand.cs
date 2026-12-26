using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class CopyCommand(FileService files, FileTransfers transfers) : IShellCommand
{
    public string Name => "copy";

    public IReadOnlyList<string> OtherNames => ["cp", "copydir"];

    public string Summary => "Copies files or directories";

    public string Usage => "copy <source...> <destination>";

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
            context.Output.WriteLine(transfers.Copy(session.Identity, session.Resolve(source), destination, _ => context.Terminal.ThrowIfInterrupted()));
        }

        return ExitCode.Success;
    }
}
