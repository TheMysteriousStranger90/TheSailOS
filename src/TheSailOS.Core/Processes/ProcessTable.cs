namespace TheSailOS.Core.Processes;

/// <summary>Everything that runs. Each process is a thread of the kernel.</summary>
public sealed class ProcessTable(ISystemProbe probe, TimeProvider clock)
{
    /// <summary>A stack of the kernel has no guard at its end, so there is more room than the usual 256 KiB.</summary>
    private const int StackSize = 1024 * 1024;

    /// <summary>Cosmos has room for 256 threads, its own included.</summary>
    private const int MaximumProcesses = 100;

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

    /// <summary>Starts a process on a new thread.</summary>
    /// <param name="name">Its name, visible to everybody.</param>
    /// <param name="owner">The user it belongs to.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="body">What it does. It should look at <see cref="SailProcess.IsCancelled"/> regularly.</param>
    public SailProcess Start(string name, string owner, ProcessKind kind, Action<SailProcess> body)
    {
        SailProcess process = Add(name, owner, kind, onCancel: null);
        new Thread(() => Run(process, body), StackSize) { IsBackground = true }.Start();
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
