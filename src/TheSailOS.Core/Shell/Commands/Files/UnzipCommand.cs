using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class UnzipCommand(FileService files, FileTransfers transfers) : IShellCommand
{
    public string Name => "unzip";

    public IReadOnlyList<string> OtherNames => ["unpack"];

    public string Summary => "Unpacks a ZIP, TAR or GZ file into a new directory";

    public string Usage => "unzip [-l only list] <archive> [directory]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!CommandOptions.TryParse(context.Arguments, "l", "", out CommandOptions? options) || options.Operands.Count is not (1 or 2))
        {
            return ExitCode.InvalidUsage;
        }

        ShellSession session = context.Session;
        SailPath archive = session.Resolve(options.Operands[0]);
        if (options.Has('l'))
        {
            ArchiveReader.Read(files.OpenReader(session.Identity, archive), (entry, _) =>
            {
                context.Terminal.ThrowIfInterrupted();
                context.Output.WriteLine($"{(entry.IsDirectory ? "" : entry.Size < 0 ? "?" : ByteText.Format(entry.Size)),10}  {entry.Path}{(entry.IsDirectory ? "/" : "")}");
            }, context.Terminal.ThrowIfInterrupted);
            return ExitCode.Success;
        }

        SailPath directory = options.Operands.Count == 2 ? session.Resolve(options.Operands[1]) : session.CurrentDirectory;
        (SailPath target, int skipped) = transfers.Unpack(session.Identity, archive, directory, _ => context.Terminal.ThrowIfInterrupted());
        context.Output.WriteLine(target);
        if (skipped > 0)
        {
            context.Error.WriteLine($"{Name}: {skipped} links or special files were left out");
        }

        return ExitCode.Success;
    }
}
