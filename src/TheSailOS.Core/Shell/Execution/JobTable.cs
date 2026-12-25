using TheSailOS.Core.Shell.Syntax;

namespace TheSailOS.Core.Shell.Execution;

/// <summary>The background jobs of a session. A job stays in the table until its result was shown.</summary>
public sealed class JobTable
{
    private const int MaximumJobs = 8;

    private readonly Lock _lock = new();
    private readonly SortedDictionary<int, ShellJob> _jobs = [];

    public IReadOnlyList<ShellJob> Jobs
    {
        get
        {
            lock (_lock)
            {
                return [.. _jobs.Values];
            }
        }
    }

    public ShellJob Get(int id)
    {
        lock (_lock)
        {
            return _jobs.TryGetValue(id, out ShellJob? job) ? job : throw new ArgumentException($"There is no job {id}.");
        }
    }

    public void Remove(ShellJob job)
    {
        ArgumentNullException.ThrowIfNull(job);

        lock (_lock)
        {
            _jobs.Remove(job.Id);
        }
    }

    public void CancelAll()
    {
        foreach (ShellJob job in Jobs)
        {
            job.Cancel();
        }
    }

    internal ShellJob Start(string text, ShellSession session, CommandInterpreter interpreter, ShellNode node, ShellFrame frame)
    {
        ShellJob job;
        lock (_lock)
        {
            if (_jobs.Count >= MaximumJobs)
            {
                throw new ShellException($"There are already {MaximumJobs} jobs. Use 'wait' or 'kill' first.");
            }

            int id = 1;
            while (_jobs.ContainsKey(id))
            {
                id++;
            }

            job = new ShellJob(id, text, session, interpreter, node, frame);
            _jobs.Add(id, job);
        }

        job.Start();
        return job;
    }
}
