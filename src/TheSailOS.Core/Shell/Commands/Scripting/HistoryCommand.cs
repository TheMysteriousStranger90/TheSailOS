using System.Globalization;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class HistoryCommand(FileService files) : IShellCommand
{
    public string Name => "history";

    public string Summary => "Shows the commands you typed; a line that starts with a space is not kept";

    public string Usage => "history [number of commands], or history clear";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        CommandHistory history = context.Session.History;
        int count = history.Entries.Count;
        if (context.Arguments is ["clear"])
        {
            history.Clear();
            UserShellFiles.SaveHistory(files, context.Session);
            return ExitCode.Success;
        }

        if (context.Arguments.Count > 1
            || (context.Arguments.Count == 1 && !int.TryParse(context.Arguments[0], NumberStyles.None, CultureInfo.InvariantCulture, out count)))
        {
            return ExitCode.InvalidUsage;
        }

        for (int i = Math.Max(0, history.Entries.Count - count); i < history.Entries.Count; i++)
        {
            context.Output.WriteLine($"{i + 1,4}  {history.Entries[i]}");
        }

        return ExitCode.Success;
    }
}
