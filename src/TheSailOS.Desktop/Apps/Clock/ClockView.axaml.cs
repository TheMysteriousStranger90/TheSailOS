using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Apps.Clock;

public sealed partial class ClockView : UserControl
{
    /// <summary>The tenths of the stopwatch. It runs only while they can be seen.</summary>
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private ClockViewModel? _clock;

    public ClockView()
    {
        InitializeComponent();
        _timer.Tick += (_, _) =>
        {
            if (IsEffectivelyVisible)
            {
                _clock?.RefreshStopwatch();
            }
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_clock is not null)
        {
            _clock.PropertyChanged -= OnClockChanged;
        }

        _clock = DataContext as ClockViewModel;
        if (_clock is not null)
        {
            _clock.PropertyChanged += OnClockChanged;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    private void OnClockChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is nameof(ClockViewModel.Tab) or nameof(ClockViewModel.IsMeasuring))
        {
            _timer.IsEnabled = _clock is { ShowsStopwatch: true, IsMeasuring: true };
        }
    }
}
