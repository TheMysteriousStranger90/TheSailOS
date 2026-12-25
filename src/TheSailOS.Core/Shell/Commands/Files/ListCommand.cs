using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ListCommand(FileService files) : IShellCommand
{
    public string Name => "ls";

    public IReadOnlyList<string> OtherNames => ["dir"];

    public string Summary => "Lists directories with owners and permissions";

    public string Usage => "ls [-a hidden files too] [-1 names only] [path...]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "a1l", "", out CommandOptions? options))
        {
            return ExitCode.InvalidUsage;
        }

        ShellSession session = context.Session;
        FileEntry[] named = [.. options.Operands.Select(path => files.GetEntry(session.Identity, session.Resolve(path)))];
        Print([.. named.Where(entry => !entry.IsDirectory)], options, context.Output);

        SailPath[] directories = options.Operands.Count == 0
            ? [session.CurrentDirectory]
            : [.. named.Where(entry => entry.IsDirectory).Select(entry => entry.Path)];
        foreach (SailPath directory in directories)
        {
            if (named.Length > 1)
            {
                context.Output.WriteLine($"{directory}:");
            }

            Print([.. files.List(session.Identity, directory).Where(entry => !entry.IsHidden || options.Has('a'))], options, context.Output);
        }

        return ExitCode.Success;
    }

    private static void Print(IReadOnlyList<FileEntry> entries, CommandOptions options, TextWriter output)
    {
        int ownerWidth = entries.Select(entry => entry.Ownership.Owner.Length).DefaultIfEmpty().Max();
        foreach (FileEntry entry in entries)
        {
            string size = entry.IsDirectory ? "" : entry.Size.ToString(CultureInfo.InvariantCulture);
            output.WriteLine(options.Has('1')
                ? entry.Name
                : $"{(entry.IsDirectory ? 'd' : '-')}{entry.Ownership.Permissions}  {entry.Ownership.Owner.PadRight(ownerWidth)}  {size,10}  {entry.Name}{(entry.IsDirectory ? "/" : "")}");
        }
    }
}
