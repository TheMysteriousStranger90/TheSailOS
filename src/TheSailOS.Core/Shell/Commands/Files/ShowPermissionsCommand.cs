using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ShowPermissionsCommand(FileService files) : IShellCommand
{
    public string Name => "permissions";

    public string Summary => "Shows who owns something and who may use it";

    public string Usage => "permissions <path>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var path])
        {
            return ExitCode.InvalidUsage;
        }

        FileEntry entry = files.GetEntry(context.Session.Identity, context.Session.Resolve(path));
        context.Output.WriteLine(entry.Path);
        context.Output.WriteLine($"Owner:       {entry.Ownership.Owner}");
        context.Output.WriteLine($"Group:       {entry.Ownership.Group}");
        context.Output.WriteLine($"Permissions: {entry.Ownership.Permissions}");
        return ExitCode.Success;
    }
}
