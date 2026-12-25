using System.Globalization;
using TheSailOS.Core.Logging;

namespace TheSailOS.Core.Shell.Commands;

public sealed class LogCommand(EventLog log) : IShellCommand
{
    private const int DefaultCount = 20;

    public string Name => "log";

    public string Summary => "Shows the latest system events";

    public string Usage => "log [number of events]";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        int count = DefaultCount;
        if (context.Arguments.Count > 1
            || (context.Arguments is [var text] && !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count)))
        {
            return ExitCode.InvalidUsage;
        }

        foreach (string line in log.ReadLast(count))
        {
            context.Output.WriteLine(line.Replace('\t', ' '));
        }

        if (log.LostEvents > 0)
        {
            context.Error.WriteLine($"{log.LostEvents} events could not be written.");
        }

        return ExitCode.Success;
    }
}
