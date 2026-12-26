using TheSailOS.Core.History;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Services;

/// <summary>Looks after the time machine: marks moments by itself, drops what is too old and clears up after a power failure.</summary>
public sealed class HistoryService(SailSystem system, IDiskControl disks) : SystemService
{
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromMinutes(5);

    public override string Name => "history";

    public override string Description => "Takes snapshots and drops old versions of the time machine";

    public override void Run(SailProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);
        Prepare();
        do
        {
            Check();
        }
        while (process.Sleep(s_checkInterval));
    }

    /// <summary>What has to be done once after a start.</summary>
    internal void Prepare()
    {
        try
        {
            lock (system.Store.SyncRoot)
            {
                system.History.SetCapacity((long)disks.GetSpace().Total);
            }
        }
        catch (IOException)
        {
            // The volume does not know its size; then only the setting counts.
        }

        system.History.DeleteLeftovers();
    }

    internal void Check()
    {
        system.History.DropExpired();
        int hours = system.Settings["history.snapshot-hours"];
        if (hours == 0 || system.Settings["history.enabled"] == 0)
        {
            return;
        }

        IReadOnlyList<HistoryStep> steps = system.History.Steps;
        HistoryStep? last = steps.LastOrDefault(step => step.IsSnapshot && step.User == Identity.SystemName);

        // Without any change since then a new one would show the same.
        if (steps.Count > 0 && steps[^1] != last && (last is null || system.Clock.GetUtcNow() - last.Time >= TimeSpan.FromHours(hours)))
        {
            system.History.NoteSnapshot(Identity.SystemName, "");
        }
    }
}
