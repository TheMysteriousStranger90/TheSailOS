using TheSailOS.Core.Storage;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Scheduling;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Controls;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Monitor;

/// <summary>What is running, and how busy the machine is.</summary>
public sealed partial class MonitorViewModel : ObservableObject, IRefreshable
{
    private static readonly TimeSpan s_interval = TimeSpan.FromSeconds(1);

    private readonly DesktopViewModel _desktop;
    private readonly LoadMeter _meter;
    private readonly List<double> _processor = [];
    private readonly List<double> _memory = [];
    private TimeSpan _measured;

    public MonitorViewModel(DesktopViewModel desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        _meter = new LoadMeter(desktop.Context.Runtime.Processes);
        Measure();
    }

    public Localizer L => _desktop.L;

    public ObservableCollection<ProcessRowViewModel> Processes { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanStop))]
    public partial ProcessRowViewModel? Selected { get; set; }

    /// <summary>The last minute, in percent.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<double> ProcessorHistory { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<double> MemoryHistory { get; private set; } = [];

    [ObservableProperty]
    public partial string ProcessorText { get; private set; } = "";

    [ObservableProperty]
    public partial string MemoryText { get; private set; } = "";

    [ObservableProperty]
    public partial string UptimeText { get; private set; } = "";

    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <summary>Services are stopped in the settings.</summary>
    public bool CanStop => Selected is { Process.Kind: not ProcessKind.Service };

    public void Refresh()
    {
        // The desktop asks more often than the numbers mean something.
        if (_desktop.Context.Runtime.Processes.Probe.Uptime - _measured >= s_interval)
        {
            Measure();
        }
    }

    [RelayCommand]
    public void Stop()
    {
        if (Selected is not { } selected)
        {
            return;
        }

        try
        {
            ProcessTable.Stop(selected.Process, _desktop.Session.Identity);
            Message = null;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or ArgumentException)
        {
            Message = exception.Message;
        }
    }

    [RelayCommand]
    public void ShowServices() => _desktop.ShowSettings("services");

    private static IReadOnlyList<double> Remember(List<double> history, double value)
    {
        history.Add(value);
        if (history.Count > HistoryGraph.Capacity)
        {
            history.RemoveAt(0);
        }

        // Another object, because the graph looks for changes by comparing.
        return [.. history];
    }

    private void Measure()
    {
        LoadSample sample = _meter.Measure();
        _measured = _desktop.Context.Runtime.Processes.Probe.Uptime;
        double memory = sample.TotalMemory > 0 ? 100.0 * sample.UsedMemory / sample.TotalMemory : 0;
        ProcessorHistory = Remember(_processor, sample.ProcessorPercent);
        MemoryHistory = Remember(_memory, memory);
        ProcessorText = $"{(int)sample.ProcessorPercent} %";
        MemoryText = TextSet.Format(L.Current.Apps.MemoryUse, ByteText.Format(sample.UsedMemory), ByteText.Format(sample.TotalMemory));
        UptimeText = TimeText.Format(TimeSpan.FromSeconds(Math.Floor(_measured.TotalSeconds)));

        for (int i = Processes.Count - 1; i >= 0; i--)
        {
            if (!sample.Processes.Any(load => load.Process == Processes[i].Process))
            {
                Processes.RemoveAt(i);
            }
        }

        foreach (ProcessLoad load in sample.Processes)
        {
            ProcessRowViewModel? row = Processes.FirstOrDefault(row => row.Process == load.Process);
            if (row is null)
            {
                row = new ProcessRowViewModel(load.Process, L);
                Processes.Add(row);
            }

            row.Update(load.Percent);
        }

        OnPropertyChanged(nameof(CanStop));
    }
}
