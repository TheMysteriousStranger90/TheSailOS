namespace TheSailOS.Core.Processes;

/// <summary>Measures how busy the machine is between two looks at it.</summary>
public sealed class LoadMeter(ProcessTable processes)
{
    private Dictionary<int, TimeSpan> _times = [];
    private TimeSpan _busy = processes.Probe.BusyTime;
    private TimeSpan _uptime = processes.Probe.Uptime;

    /// <summary>The load since the last call.</summary>
    public LoadSample Measure()
    {
        ISystemProbe probe = processes.Probe;
        TimeSpan busy = probe.BusyTime;
        TimeSpan uptime = probe.Uptime;
        double elapsed = Math.Max((uptime - _uptime).TotalMilliseconds, 1);

        var times = new Dictionary<int, TimeSpan>();
        var shares = new List<ProcessLoad>();
        foreach (SailProcess process in processes.Processes)
        {
            TimeSpan time = process.ProcessorTime;
            times.Add(process.Id, time);

            // One that was not there last time has used all of its time since then.
            shares.Add(new ProcessLoad(process, ToPercent(time - _times.GetValueOrDefault(process.Id), elapsed)));
        }

        double total = ToPercent(busy - _busy, elapsed * probe.ProcessorCount);
        (_times, _busy, _uptime) = (times, busy, uptime);
        return new LoadSample(total, probe.TotalMemory - probe.FreeMemory, probe.TotalMemory, shares);
    }

    private static double ToPercent(TimeSpan part, double wholeMilliseconds) => Math.Clamp(100 * part.TotalMilliseconds / wholeMilliseconds, 0, 100);
}
