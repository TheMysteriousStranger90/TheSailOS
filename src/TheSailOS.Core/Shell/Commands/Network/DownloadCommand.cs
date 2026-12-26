using System.Text;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class DownloadCommand(DownloadManager downloads) : IShellCommand
{
    private const int MaximumOutput = 8 * 1024 * 1024;
    private const int BarLength = 24;

    public string Name => "download";

    public IReadOnlyList<string> OtherNames => ["wget", "httpget"];

    public string Summary => "Loads a file from the web; Ctrl+C pauses it";

    public string Usage => "download [-o file or directory, - for the screen] [-c SHA-256] <address>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "", "oc", out CommandOptions? options)
            || options.Operands.Count != 1
            || !WebAddress.TryParse(options.Operands[0], out Uri? address)
            || (options.Get('c') is { } checksum && (checksum.Length != 64 || !checksum.All(char.IsAsciiHexDigit))))
        {
            return ExitCode.InvalidUsage;
        }

        if (options.Get('o') == "-")
        {
            using WebAnswer answer = WebLoader.Open(new WebQuery(address) { MayBePacked = true });
            context.Output.Write(RemoteText.Decode(answer.ReadAll(MaximumOutput)));
            return ExitCode.Success;
        }

        SailPath target = options.Get('o') is { } name ? context.Session.Resolve(name) : context.Session.CurrentDirectory;
        Download download = downloads.Add(context.Session, address, target, options.Get('c'));
        return Watch(context, download.Id);
    }

    /// <summary>Shows how a download goes on until it ends.</summary>
    internal int Watch(CommandContext context, string id)
    {
        string shown = "";
        while (true)
        {
            Download? download = downloads.Find(context.Session, id);
            string line = download is null ? "" : Describe(download);
            bool isOver = download is not { IsActive: true };
            if (context.Terminal.IsInteractive && line != shown)
            {
                context.Error.Write("\r" + line.PadRight(shown.Length));
                shown = line;
            }

            if (isOver)
            {
                if (shown.Length > 0)
                {
                    context.Error.WriteLine();
                }

                return End(context, download);
            }

            if (context.Terminal.IsInterrupted())
            {
                downloads.Pause(context.Session, id);
                context.Error.WriteLine();
                context.Error.WriteLine("Paused. 'downloads' shows how to go on.");
                return ExitCode.Failure;
            }

            Thread.Sleep(100);
        }
    }

    internal static string Describe(Download download)
    {
        var text = new StringBuilder();
        if (download.Percent is { } percent)
        {
            int filled = percent * BarLength / 100;
            text.Append('[').Append('#', filled).Append('.', BarLength - filled).Append("] ").Append(percent).Append(" %  ");
        }

        text.Append(ByteText.Format(download.Received));
        if (download is { Total: { } total, State: not DownloadState.Done })
        {
            text.Append(" of ").Append(ByteText.Format(total));
        }

        if (download.BytesPerSecond > 0)
        {
            text.Append(", ").Append(ByteText.Format(download.BytesPerSecond)).Append("/s");
        }

        return text.ToString();
    }

    private static int End(CommandContext context, Download? download)
    {
        switch (download)
        {
            case { State: DownloadState.Done }:
                context.Output.WriteLine($"{download.Target}");
                return ExitCode.Success;
            case { State: DownloadState.Failed }:
                context.Error.WriteLine($"download: {download.Error}");
                return ExitCode.Failure;
            default:
                return ExitCode.Failure;
        }
    }
}
