using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands;

public sealed class EjectCommand(VolumeManager volumes) : IShellCommand
{
    public string Name => "eject";

    public string Summary => "Writes everything to a USB stick or closes a CD, so that it can be taken out";

    public string Usage => "eject <name>";

    public IReadOnlyList<string> OtherNames => ["umount"];

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Arguments is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        // The path is what one has in mind while working with it.
        volumes.Eject(context.Session.Identity, name.TrimEnd('/')[(name.TrimEnd('/').LastIndexOf('/') + 1)..]);
        context.Output.WriteLine("It can be taken out now.");
        return ExitCode.Success;
    }
}
