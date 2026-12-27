using System.Globalization;
using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class DownloadsCommand(DownloadManager downloads) : IShellCommand
{
    public string Name => "downloads";

    public string Summary => "Lists your downloads, or pauses, continues and removes one";

    public string Usage => "downloads, or downloads pause|resume|remove <number>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IReadOnlyList<Download> all = downloads.GetAll(context.Session);
        if (context.Arguments.Count == 0)
        {
            foreach ((int index, Download download) in all.Index())
            {
                context.Output.WriteLine($"{index + 1,3}  {download.State,-8} {download.Target.Name}  {DownloadCommand.Describe(download)}  {download.Error}".TrimEnd());
            }

            return ExitCode.Success;
        }

        if (context.Arguments is not [var action, var text]
            || action is not ("pause" or "resume" or "remove")
            || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
        {
            return ExitCode.InvalidUsage;
        }

        if (number < 1 || number > all.Count)
        {
            context.Error.WriteLine($"{Name}: there is no download {number}");
            return ExitCode.Failure;
        }

        string id = all[number - 1].Id;
        switch (action)
        {
            case "pause":
                downloads.Pause(context.Session, id);
                break;
            case "resume":
                downloads.Resume(context.Session, id);
                break;
            default:
                downloads.Remove(context.Session, id);
                break;
        }

        return ExitCode.Success;
    }
}
