using System.Collections.Concurrent;

namespace TheSailOS.Desktop.Tests;

/// <summary>
/// Stands for the UI thread in tests without a screen: what comes back from another thread waits until the test
/// looks, so that nothing changes a view model while the test uses it.
/// </summary>
internal sealed class UiThreadContext : SynchronizationContext
{
    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _posted = new();

    public override void Post(SendOrPostCallback d, object? state) => _posted.Enqueue((d, state));

    public void Run()
    {
        while (_posted.TryDequeue(out (SendOrPostCallback Callback, object? State) next))
        {
            next.Callback(next.State);
        }
    }
}
