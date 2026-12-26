using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Apps.Sheets;

public sealed partial class SheetView : UserControl
{
    public SheetView()
    {
        InitializeComponent();
        Cells.EditRequested += FocusFormula;

        // A click into the field begins to change the cell too.
        FormulaBox.GotFocus += (_, _) =>
        {
            if (DataContext is SheetViewModel { IsEditing: false } sheet)
            {
                sheet.BeginEdit(null);
            }
        };
        FormulaBox.AddHandler(KeyDownEvent, OnFormulaKey, RoutingStrategies.Tunnel);
    }

    private void FocusFormula()
    {
        FormulaBox.Focus();

        // The text comes with the binding.
        Dispatcher.UIThread.Post(() => FormulaBox.CaretIndex = FormulaBox.Text?.Length ?? 0, DispatcherPriority.Input);
        FormulaBox.CaretIndex = FormulaBox.Text?.Length ?? 0;
    }

    private void OnFormulaKey(object? sender, KeyEventArgs args)
    {
        if (DataContext is not SheetViewModel sheet)
        {
            return;
        }

        switch (args.Key)
        {
            case Key.Enter:
                sheet.Commit();
                sheet.Move(0, args.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
                break;
            case Key.Tab:
                sheet.Commit();
                sheet.Move(args.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1, 0);
                break;
            case Key.Escape:
                sheet.CancelEdit();
                break;
            default:
                return;
        }

        args.Handled = true;
        Cells.Focus();
    }
}
