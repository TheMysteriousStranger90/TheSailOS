using TheSailOS.Core.Security;

namespace TheSailOS.Core.Processes;

/// <summary>Everything that runs. Each process has a thread of the kernel for itself.</summary>
public sealed class ProcessTable(ISystemProbe probe, TimeProvider clock)
{
    /// <summary>Cosmos has room for 256 threads, its own included.</summary>
    private const int MaximumProcesses = 100;

    /// <summary>What has to be left for a new thread. Cosmos stops the machine if it cannot get a stack.</summary>
    private const long MinimumFreeMemory = 16 * 1024 * 1024;

    private readonly Lock _lock = new();
    private readonly SortedDictionary<int, SailProcess> _processes = [];
    private int _lastId;

    public ISystemProbe Probe => probe;

    public IReadOnlyList<SailProcess> Processes
    {
        get
        {
            lock (_lock)
            {
                return [.. _processes.Values];
            }
        }
    }

    /// <summary>Starts threads in advance, at a time when there is enough memory for them.</summary>
    public static void Prepare(int threads) => WorkerThreads.Prepare(threads);

    /// <summary>Starts a process on a thread of its own.</summary>
    /// <param name="name">Its name, visible to everybody.</param>
    /// <param name="owner">The user it belongs to.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="body">What it does. It should look at <see cref="SailProcess.IsCancelled"/> regularly.</param>
    /// <param name="onCancel">Called when it is asked to stop, if it waits for something and cannot look.</param>
    public SailProcess Start(string name, string owner, ProcessKind kind, Action<SailProcess> body, Action? onCancel = null)
    {
        EnsureMemory();
        SailProcess process = Add(name, owner, kind, onCancel);
        WorkerThreads.Run(() => Run(process, body));
        return process;
    }

    /// <summary>Runs a process on the calling thread and returns when it has ended.</summary>
    /// <param name="name">Its name, visible to everybody.</param>
    /// <param name="owner">The user it belongs to.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="body">What it does.</param>
    /// <param name="onCancel">Called when it is asked to stop.</param>
    public void RunHere(string name, string owner, ProcessKind kind, Action<SailProcess> body, Action onCancel)
    {
        SailProcess process = Add(name, owner, kind, onCancel);
        Run(process, body);
        if (process.Failure is { } failure)
        {
            throw new InvalidOperationException(failure.Message, failure);
        }
    }

    /// <summary>Asks a process to stop.</summary>
    /// <param name="process">Not a service: those belong to <see cref="Services.ServiceManager"/>.</param>
    /// <param name="identity">Its owner or an administrator.</param>
    /// <exception cref="UnauthorizedAccessException">It belongs to somebody else.</exception>
    public static void Stop(SailProcess process, Identity identity)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(identity);

        if (process.Kind == ProcessKind.Service)
        {
            throw new ArgumentException($"'{process.Name}' is a service. Use 'service stop {process.Name}'.");
        }

        if (!identity.IsAdministrator && !identity.Is(process.Owner))
        {
            throw new UnauthorizedAccessException($"This process belongs to {process.Owner}.");
        }

        process.Cancel();
    }

    private void EnsureMemory()
    {
        if (WorkerThreads.HasIdle || probe.FreeMemory >= MinimumFreeMemory)
        {
            return;
        }

        GC.Collect();
        if (probe.FreeMemory < MinimumFreeMemory)
        {
            throw new InvalidOperationException("There is not enough memory for another process.");
        }
    }

    private SailProcess Add(string name, string owner, ProcessKind kind, Action? onCancel)
    {
        lock (_lock)
        {
            if (_processes.Count >= MaximumProcesses)
            {
                throw new InvalidOperationException($"There are already {MaximumProcesses} processes.");
            }

            var process = new SailProcess(++_lastId, name, owner, kind, clock.GetUtcNow(), probe, onCancel);
            _processes.Add(process.Id, process);
            return process;
        }
    }

    private void Run(SailProcess process, Action<SailProcess> body)
    {
        try
        {
            process.Run(body);
        }
        finally
        {
            lock (_lock)
            {
                _processes.Remove(process.Id);
            }
        }
    }
}
