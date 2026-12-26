using TheSailOS.Core.Logging;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Services;

/// <summary>Starts and stops the services. Which ones start in another way than by default is kept in <c>/System/services.db</c>.</summary>
public sealed class ServiceManager
{
    private static readonly TimeSpan s_stopTimeout = TimeSpan.FromSeconds(10);

    private readonly Lock _lock = new();
    private readonly ProcessTable _processes;
    private readonly EventLog _log;
    private readonly RecordFile _file;
    private readonly SortedDictionary<string, SystemService> _services = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SailProcess> _running = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Those that do not start by themselves although they would, or do although they would not.</summary>
    private readonly HashSet<string> _changed = new(StringComparer.OrdinalIgnoreCase);

    public ServiceManager(DiskStore store, ProcessTable processes, EventLog log)
    {
        _processes = processes;
        _log = log;
        _file = new RecordFile(store, SailPath.Parse("/System/services.db"), "services 1");
        foreach (string[] fields in _file.Load() ?? [])
        {
            _changed.Add(fields[0]);
        }
    }

    public IReadOnlyCollection<SystemService> Services => _services.Values;

    /// <summary>Called while the system starts, before <see cref="StartAll"/>.</summary>
    public void Register(SystemService service)
    {
        ArgumentNullException.ThrowIfNull(service);

        _services.Add(service.Name, service);
    }

    public void StartAll()
    {
        foreach (SystemService service in _services.Values.Where(service => IsEnabled(service.Name)))
        {
            Start(service.Name);
        }
    }

    public bool IsRunning(string name)
    {
        lock (_lock)
        {
            return _running.TryGetValue(name, out SailProcess? process) && !process.IsFinished;
        }
    }

    public bool IsEnabled(string name)
    {
        lock (_lock)
        {
            return Get(name).StartsByDefault != _changed.Contains(name);
        }
    }

    public void Start(string name)
    {
        SystemService service = Get(name);
        lock (_lock)
        {
            if (IsRunning(name))
            {
                throw new ArgumentException($"The service '{service.Name}' is already running.");
            }

            _running[service.Name] = _processes.Start(service.Name, Identity.SystemName, ProcessKind.Service, process =>
            {
                try
                {
                    service.Run(process);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _log.Write(EventLevel.Error, Identity.SystemName, $"Service {service.Name} failed: {exception.Message}");
                    throw;
                }
            });
        }
    }

    /// <summary>Asks a service to stop and waits until it has.</summary>
    public void Stop(string name)
    {
        SystemService service = Get(name);
        SailProcess? process;
        lock (_lock)
        {
            process = _running.GetValueOrDefault(service.Name);
        }

        if (process is null || process.IsFinished)
        {
            throw new ArgumentException($"The service '{service.Name}' is not running.");
        }

        process.Cancel();
        long end = Environment.TickCount64 + (long)s_stopTimeout.TotalMilliseconds;
        while (!process.IsFinished)
        {
            if (Environment.TickCount64 > end)
            {
                throw new TimeoutException($"The service '{service.Name}' has not stopped yet.");
            }

            Thread.Sleep(20);
        }
    }

    /// <summary>Decides whether a service starts together with the system.</summary>
    public void SetEnabled(string name, bool isEnabled)
    {
        SystemService service = Get(name);
        lock (_lock)
        {
            bool isChanged = isEnabled == service.StartsByDefault ? _changed.Remove(service.Name) : _changed.Add(service.Name);
            if (isChanged)
            {
                _file.Save(_changed.Order(StringComparer.OrdinalIgnoreCase).Select(changed => new[] { changed }));
            }
        }
    }

    private SystemService Get(string name) =>
        _services.GetValueOrDefault(name) ?? throw new ArgumentException($"There is no service '{name}'.");
}
