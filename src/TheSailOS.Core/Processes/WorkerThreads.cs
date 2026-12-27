namespace TheSailOS.Core.Processes;

/// <summary>
/// The threads of the processes. They never end but wait for the next process, because Cosmos does not give the
/// memory of a stack back: a thread for each process would use up the memory of the machine sooner or later.
/// </summary>
internal static class WorkerThreads
{
    /// <summary>A stack of the kernel has no guard at its end, so there is more room than the usual 256 KiB.</summary>
    public const int StackSize = 1024 * 1024;

    private static readonly Lock s_lock = new();
    private static readonly Stack<Worker> s_idle = [];

    /// <summary>Whether <see cref="Run"/> can do without a new thread.</summary>
    public static bool HasIdle
    {
        get
        {
            lock (s_lock)
            {
                return s_idle.Count > 0;
            }
        }
    }

    /// <summary>Starts threads in advance, while there is plenty of memory in one piece.</summary>
    public static void Prepare(int count)
    {
        for (int i = 0; i < count; i++)
        {
            StartNew(static () => { });
        }
    }

    /// <param name="work">What to do. It must not throw.</param>
    public static void Run(Action work)
    {
        Worker? worker;
        lock (s_lock)
        {
            s_idle.TryPop(out worker);
        }

        if (worker is null)
        {
            StartNew(work);
        }
        else
        {
            worker.Give(work);
        }
    }

    private static void StartNew(Action work) => new Worker(work).Start();

    private sealed class Worker(Action first)
    {
        private readonly object _signal = new();
        private Action? _work = first;

        public void Start() => new Thread(Loop, StackSize) { IsBackground = true }.Start();

        public void Give(Action work)
        {
            lock (_signal)
            {
                _work = work;
                Monitor.Pulse(_signal);
            }
        }

        private void Loop()
        {
            while (true)
            {
                Take()();
                lock (s_lock)
                {
                    s_idle.Push(this);
                }
            }
        }

        private Action Take()
        {
            lock (_signal)
            {
                while (_work is null)
                {
                    Monitor.Wait(_signal);
                }

                Action work = _work;
                _work = null;
                return work;
            }
        }
    }
}
