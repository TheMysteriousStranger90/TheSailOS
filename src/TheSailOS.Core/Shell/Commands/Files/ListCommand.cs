using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ListCommand(FileService files) : IShellCommand
{
    public string Name => "ls";

    public string Summary => "Lists a directory with owners and permissions";

    public string Usage => "ls [directory]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count > 1)
        {
            return ExitCode.InvalidUsage;
        }

        SailPath directory = context.Arguments is [var path] ? context.Session.Resolve(path) : context.Session.CurrentDirectory;
        IReadOnlyList<FileEntry> entries = files.List(context.Session.Identity, directory);
        int ownerWidth = entries.Select(entry => entry.Ownership.Owner.Length).DefaultIfEmpty().Max();

        foreach (FileEntry entry in entries)
        {
            string size = entry.IsDirectory ? "" : entry.Size.ToString(CultureInfo.InvariantCulture);
            context.Output.WriteLine(
                $"{(entry.IsDirectory ? 'd' : '-')}{entry.Ownership.Permissions}  {entry.Ownership.Owner.PadRight(ownerWidth)}  {size,10}  {entry.Name}{(entry.IsDirectory ? "/" : "")}");
        }

        return ExitCode.Success;
    }
}
