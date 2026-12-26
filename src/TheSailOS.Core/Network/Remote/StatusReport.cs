using System.Globalization;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Network.Remote;

/// <summary>Collects how the system is doing.</summary>
internal sealed class StatusReport(SystemRuntime runtime)
{
    private const int ShownEvents = 8;
    private const int SearchedEvents = 300;

    /// <summary>In less time the load of the processor means nothing.</summary>
    private const long MeasureMilliseconds = 1500;

    private readonly Lock _lock = new();
    private LoadMeter? _meter;
    private LoadSample? _load;
    private long _measuredAt;

    /// <param name="identity">Who wants to know. Some of it is for administrators only.</param>
    /// <param name="texts">The language.</param>
    public StatusState Create(Identity identity, StatusTexts texts)
    {
        LoadSample load = Measure();
        VolumeSpace space;
        lock (runtime.System.Store.SyncRoot)
        {
            space = runtime.Disks.GetSpace();
        }

        ulong used = space.Total - Math.Min(space.Free, space.Total);
        TimeSpan uptime = runtime.Processes.Probe.Uptime;
        NetworkStatus network = runtime.NetworkControl.GetStatus();
        return new StatusState(
            identity.Name,
            [
                new(texts.Processor, (int)load.ProcessorPercent, $"{(int)load.ProcessorPercent} %"),
                new(texts.Memory, Share(load.UsedMemory, load.TotalMemory), string.Format(CultureInfo.InvariantCulture, texts.Of, ByteText.Format(load.UsedMemory), ByteText.Format(load.TotalMemory))),
                new(texts.Disk, Share(used, space.Total), string.Format(CultureInfo.InvariantCulture, texts.Of, ByteText.Format(used), ByteText.Format(space.Total))),
            ],
            [
                (texts.Uptime, string.Format(CultureInfo.InvariantCulture, texts.UptimeFormat, (int)uptime.TotalDays, uptime.Hours, uptime.Minutes)),
                (texts.Time, runtime.Clock.GetLocalNow().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                (texts.Address, network.Address?.ToString() ?? "—"),
                (texts.Processes, runtime.Processes.Processes.Count.ToString(CultureInfo.InvariantCulture)),
                (texts.Version, ProductInfo.Version),
            ],
            [.. runtime.Services.Services.Select(service => (service.Name, runtime.Services.IsRunning(service.Name)))],
            [
                .. runtime.Remote.Connections.Where(connection => identity.IsAdministrator || identity.Is(connection.UserName))
                    .Select(static connection => $"{connection.UserName}, {connection.Protocol}, {connection.Address}"),
            ],
            identity.IsAdministrator
                ? [.. runtime.System.Log.ReadEvents(SearchedEvents).Where(static entry => entry.Level != EventLevel.Info).Take(ShownEvents).Select(static entry => $"{entry.Time}  {entry.User}: {entry.Message}")]
                : []);
    }

    private static int Share(double part, double whole) => whole > 0 ? (int)Math.Clamp(100 * part / whole, 0, 100) : 0;

    /// <summary>Several browsers share one measurement, or each would make the time of the others shorter.</summary>
    private LoadSample Measure()
    {
        lock (_lock)
        {
            if (_meter is null)
            {
                _meter = new LoadMeter(runtime.Processes);
                Thread.Sleep(200);
            }

            if (_load is null || Environment.TickCount64 - _measuredAt >= MeasureMilliseconds)
            {
                _load = _meter.Measure();
                _measuredAt = Environment.TickCount64;
            }

            return _load;
        }
    }
}
