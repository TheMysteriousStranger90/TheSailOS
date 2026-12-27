using System.Globalization;
using TheSailOS.Core.Shell.Execution;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class ExitCommand : IShellCommand
{
    public string Name => "exit";

    public string Summary => "Leaves a script, or ends your session";

    public string Usage => "exit [code from 0 to 255]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        int exitCode = context.Session.LastExitCode;
        if (context.Arguments.Count > 1
            || (context.Arguments.Count == 1
                && (!int.TryParse(context.Arguments[0], NumberStyles.None, CultureInfo.InvariantCulture, out exitCode) || exitCode > 255)))
        {
            return ExitCode.InvalidUsage;
        }

        context.Frame.Flow = ShellFlow.Exit;
        context.Frame.ExitCode = exitCode;
        if (!context.Frame.IsScript)
        {
            context.Session.End();
        }

        return exitCode;
    }
}
