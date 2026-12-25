using System.Globalization;
using TheSailOS.Core.Shell.Execution;

namespace TheSailOS.Core.Shell.Commands.Scripting;

/// <summary>Finds the job for an argument such as <c>1</c> or <c>%1</c>.</summary>
internal static class JobArgument
{
    /// <param name="context">The command that was called.</param>
    /// <param name="jobs">The job, or all of them without an argument.</param>
    public static bool TryGet(CommandContext context, out IReadOnlyList<ShellJob> jobs)
    {
        jobs = [];
        if (context.Arguments.Count == 0)
        {
            jobs = context.Session.Jobs.Jobs;
            return true;
        }

        if (context.Arguments.Count > 1
            || !int.TryParse(context.Arguments[0].TrimStart('%'), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
        {
            return false;
        }

        jobs = [context.Session.Jobs.Get(id)];
        return true;
    }
}
