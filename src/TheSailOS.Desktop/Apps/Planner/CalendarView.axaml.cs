using Avalonia.Controls;
using Avalonia.Input;

namespace TheSailOS.Desktop.Apps.Planner;

public sealed partial class CalendarView : UserControl
{
    public CalendarView()
    {
        InitializeComponent();
        MonthPanel.KeyDown += OnMonthKey;
    }

    private void OnMonthKey(object? sender, KeyEventArgs args)
    {
        if (DataContext is not CalendarViewModel calendar || args.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        args.Handled = true;
        switch (args.Key)
        {
            case Key.Left:
                calendar.Move(-1);
                break;
            case Key.Right:
                calendar.Move(1);
                break;
            case Key.Up:
                calendar.Move(-7);
                break;
            case Key.Down:
                calendar.Move(7);
                break;
            case Key.PageUp:
                calendar.ShowMonth("-1");
                break;
            case Key.PageDown:
                calendar.ShowMonth("1");
                break;
            case Key.Home:
                calendar.ShowToday();
                break;
            case Key.Enter:
                EntryBox.Focus();
                break;
            default:
                args.Handled = false;
                break;
        }
    }
}
