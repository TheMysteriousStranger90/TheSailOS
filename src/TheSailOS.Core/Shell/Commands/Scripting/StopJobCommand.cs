using TheSailOS.Core.Shell.Execution;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class StopJobCommand : IShellCommand
{
    public string Name => "kill";

    public string Summary => "Stops a background job before its next command";

    public string Usage => "kill <job number>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count == 0 || !JobArgument.TryGet(context, out IReadOnlyList<ShellJob> jobs))
        {
            return ExitCode.InvalidUsage;
        }

        jobs[0].Cancel();
        return ExitCode.Success;
    }
}
