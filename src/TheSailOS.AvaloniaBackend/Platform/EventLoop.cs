using System.Diagnostics;
using Avalonia.Rendering;
using Avalonia.Threading;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>
/// The whole UI on one thread: input, dispatcher jobs, timers and frames take turns. It never blocks on a
/// thread primitive, because in the kernel it may run on the boot thread, which must not block.
/// </summary>
internal sealed class EventLoop : IControlledDispatcherImpl, IRenderTimer
{
    private const long FrameIntervalMilliseconds = 16;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Thread _thread = Thread.CurrentThread;
    private volatile bool _isSignaled;
    private long? _timerDue;
    private long _nextFrame;

    public event Action? Signaled;

    public event Action? Timer;

    /// <summary>When a job or a timer ran last, in the time of <see cref="Now"/>.</summary>
    public long LastWork { get; private set; }

    /// <summary>Reads the input devices. Called once per turn.</summary>
    public Action? PollInput { get; set; }

    /// <summary>Waits a moment when there is nothing to do.</summary>
    public Action Idle { get; set; } = static () => Thread.Sleep(1);

    public Action<TimeSpan>? Tick { get; set; }

    /// <summary>Called after each turn of the render timer.</summary>
    public Action? FrameDrawn { get; set; }

    public bool RunsInBackground => false;

    public bool CurrentThreadIsLoopThread => Thread.CurrentThread == _thread;

    public long Now => _clock.ElapsedMilliseconds;

    public bool CanQueryPendingInput => false;

    public bool HasPendingInput => false;

    public void Signal() => _isSignaled = true;

    public void UpdateTimer(long? dueTimeInMs) => _timerDue = dueTimeInMs;

    public void RunLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (!RunOnce())
            {
                Idle();
            }
        }
    }

    /// <returns>Whether there was anything to do.</returns>
    public bool RunOnce()
    {
        bool worked = false;
        PollInput?.Invoke();

        if (_isSignaled)
        {
            _isSignaled = false;
            Signaled?.Invoke();
            worked = true;
        }

        if (_timerDue <= Now)
        {
            _timerDue = null;
            Timer?.Invoke();
            worked = true;
        }

        if (worked)
        {
            LastWork = Now;
        }

        if (Tick is not null && Now >= _nextFrame)
        {
            DrawFrame();
            worked = true;
        }

        return worked;
    }

    /// <summary>Draws what has changed now, without waiting for the next turn.</summary>
    public void DrawFrame()
    {
        _nextFrame = Now + FrameIntervalMilliseconds;
        Tick?.Invoke(_clock.Elapsed);
        FrameDrawn?.Invoke();
    }
}
