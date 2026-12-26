using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands;

public sealed class MountCommand(VolumeManager volumes) : IShellCommand
{
    public string Name => "mount";

    public string Summary => "Shows the USB sticks and CDs, or opens one";

    public string Usage => "mount [name]";

    public IReadOnlyList<string> OtherNames => ["volumes"];

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        switch (context.Arguments)
        {
            case []:
                foreach (VolumeEntry entry in volumes.Entries)
                {
                    string state = entry.Mounted is { } volume ? $"{volume.Path}, {volume.Ownership.Owner}{(volume.IsReadOnly ? ", read-only" : "")}"
                        : entry.IsReadable ? "not open"
                        : "unknown format";
                    context.Output.WriteLine($"{entry.Name,-16} {(entry.Media.Kind == MediaKind.Disc ? "CD" : "USB"),-4} {ByteText.Format((long)entry.Media.Size),10}  {state}");
                }

                return ExitCode.Success;
            case [var name]:
                context.Output.WriteLine(volumes.Open(context.Session.Identity, name).Path);
                return ExitCode.Success;
            default:
                return ExitCode.InvalidUsage;
        }
    }
}
