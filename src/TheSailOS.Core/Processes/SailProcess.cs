namespace TheSailOS.Core.Processes;

/// <summary>Something that runs on its own thread. It cannot be ended by force: it is asked to stop and does so itself.</summary>
public sealed class SailProcess
{
    private readonly ISystemProbe _probe;
    private readonly Action? _onCancel;
    private volatile bool _isCancelled;
    private volatile bool _isFinished;
    private uint _threadId;
    private TimeSpan _startTime;
    private TimeSpan _finalTime;

    internal SailProcess(int id, string name, string owner, ProcessKind kind, DateTimeOffset started, ISystemProbe probe, Action? onCancel)
    {
        Id = id;
        Name = name;
        Owner = owner;
        Kind = kind;
        Started = started;
        _probe = probe;
        _onCancel = onCancel;
    }

    public int Id { get; }

    /// <summary>Everybody can see it, so it must not contain the arguments of a command.</summary>
    public string Name { get; }

    public string Owner { get; }

    public ProcessKind Kind { get; }

    public DateTimeOffset Started { get; }

    /// <summary>Set by <see cref="Cancel"/>; the process looks at it again and again.</summary>
    public bool IsCancelled => _isCancelled;

    public bool IsFinished => _isFinished;

    /// <summary>What ended the process if it was an unexpected exception.</summary>
    public Exception? Failure { get; private set; }

    public TimeSpan ProcessorTime => _isFinished ? _finalTime : GetThreadTime() - _startTime;

    public void Cancel()
    {
        _isCancelled = true;
        _onCancel?.Invoke();
    }

    /// <summary>Waits, but not longer than until the process is asked to stop.</summary>
    /// <returns>Whether the process goes on.</returns>
    public bool Sleep(TimeSpan time)
    {
        const int CheckIntervalMilliseconds = 50;

        long end = Environment.TickCount64 + (long)time.TotalMilliseconds;
        while (!_isCancelled && Environment.TickCount64 < end)
        {
            Thread.Sleep((int)Math.Clamp(end - Environment.TickCount64, 1, CheckIntervalMilliseconds));
        }

        return !_isCancelled;
    }

    /// <summary>Runs the body on the thread of the process.</summary>
    internal void Run(Action<SailProcess> body)
    {
        // The thread may have worked for other processes before.
        _threadId = _probe.CurrentThreadId;
        _startTime = GetThreadTime();
        try
        {
            body(this);
        }
        catch (OperationCanceledException)
        {
            // Asked to stop.
        }
#pragma warning disable CA1031 // The end of the thread: whoever started the process looks at Failure.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            Failure = exception;
        }
        finally
        {
            _finalTime = GetThreadTime() - _startTime;
            _isFinished = true;
        }
    }

    private TimeSpan GetThreadTime() => _probe.GetProcessorTime(_threadId) ?? _startTime;
}
