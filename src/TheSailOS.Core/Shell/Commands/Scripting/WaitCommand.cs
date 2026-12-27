using TheSailOS.Core.Shell.Execution;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class WaitCommand : IShellCommand
{
    private const int CheckIntervalMilliseconds = 20;

    public string Name => "wait";

    public string Summary => "Waits for background jobs and prints their output";

    public string Usage => "wait [job number]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!JobArgument.TryGet(context, out IReadOnlyList<ShellJob> jobs))
        {
            return ExitCode.InvalidUsage;
        }

        int exitCode = ExitCode.Success;
        foreach (ShellJob job in jobs)
        {
            while (!job.IsFinished)
            {
                context.Terminal.ThrowIfInterrupted();
                Thread.Sleep(CheckIntervalMilliseconds);
            }

            context.Session.Jobs.Remove(job);
            context.Output.Write(job.Output);
            exitCode = job.ExitCode;
        }

        return exitCode;
    }
}
