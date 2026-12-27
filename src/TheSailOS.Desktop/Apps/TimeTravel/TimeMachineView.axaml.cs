using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;

namespace TheSailOS.Desktop.Apps.TimeTravel;

public sealed partial class TimeMachineView : UserControl
{
    private TimeMachineViewModel? _machine;

    public TimeMachineView()
    {
        InitializeComponent();
        PastList.DoubleTapped += (_, _) => (DataContext as TimeMachineViewModel)?.OpenEntry();
        PastList.KeyDown += (_, args) =>
        {
            if (DataContext is TimeMachineViewModel machine && args.Key is Key.Enter or Key.Back)
            {
                (args.Key == Key.Enter ? machine.OpenEntryCommand : machine.GoUpCommand).Execute(null);
                args.Handled = true;
            }
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_machine is not null)
        {
            _machine.PropertyChanged -= OnMachineChanged;
        }

        _machine = DataContext as TimeMachineViewModel;
        if (_machine is not null)
        {
            _machine.PropertyChanged += OnMachineChanged;
        }
    }

    /// <summary>The list that had the keys may be gone in another mode.</summary>
    private void OnMachineChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(TimeMachineViewModel.Mode) && IsKeyboardFocusWithin)
        {
            TimeBand.Focus();
        }
    }
}
