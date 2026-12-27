using TheSailOS.Core.Shell.Execution;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class ListJobsCommand : IShellCommand
{
    public string Name => "jobs";

    public string Summary => "Lists what runs in the background (started with & at the end)";

    public string Usage => "jobs";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        foreach (ShellJob job in context.Session.Jobs.Jobs)
        {
            context.Output.WriteLine($"[{job.Id}] {(job.IsFinished ? "finished" : "running"),-8}  {job.Text}");
        }

        return ExitCode.Success;
    }
}
