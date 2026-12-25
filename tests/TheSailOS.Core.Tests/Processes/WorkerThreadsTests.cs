using System.Collections.Concurrent;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.Processes;

public sealed class WorkerThreadsTests
{
    private readonly FakeProbe _probe = new();

    [Fact]
    public void Start_OneProcessAfterTheOther_DoesNotNeedNewThreads()
    {
        var table = new ProcessTable(_probe, TimeProvider.System);
        var threads = new ConcurrentDictionary<int, bool>();

        for (int i = 0; i < 200; i++)
        {
            SailProcess process = table.Start("job", "anna", ProcessKind.Job, _ => threads[Environment.CurrentManagedThreadId] = true);
            WaitUntil(() => process.IsFinished && table.Processes.Count == 0);
        }

        // Other tests use the same threads at the same time, so the number is not exactly one.
        Assert.InRange(threads.Count, 1, 60);
    }

    [Fact]
    public void Start_ManyAtOnce_RunsAllOfThemTogether()
    {
        var table = new ProcessTable(_probe, TimeProvider.System);
        using var barrier = new Barrier(20);

        SailProcess[] processes = [.. Enumerable.Range(0, 20).Select(_ => table.Start("job", "anna", ProcessKind.Job, _ => barrier.SignalAndWait(TimeSpan.FromSeconds(10))))];

        WaitUntil(() => processes.All(process => process.IsFinished));
        Assert.All(processes, process => Assert.Null(process.Failure));
    }

    [Fact]
    public void Start_AfterAFailure_TheThreadGoesOn()
    {
        var table = new ProcessTable(_probe, TimeProvider.System);
        SailProcess broken = table.Start("job", "anna", ProcessKind.Job, static _ => throw new InvalidDataException("broken"));
        WaitUntil(() => broken.IsFinished);

        bool hasRun = false;
        table.Start("job", "anna", ProcessKind.Job, _ => hasRun = true);

        WaitUntil(() => hasRun);
        Assert.IsType<InvalidDataException>(broken.Failure);
    }

    private static void WaitUntil(Func<bool> condition) =>
        Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10)), "It did not happen in time.");
}
