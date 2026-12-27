using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Apps.Calculator;

public sealed partial class CalculatorView : UserControl
{
    public CalculatorView()
    {
        InitializeComponent();

        // Whoever goes on typing after a click or a result means the end. The command runs only after these events.
        AddHandler(Button.ClickEvent, (_, _) => MoveCaret());
        AddHandler(KeyUpEvent, (_, args) =>
        {
            if (args.Key == Key.Enter)
            {
                MoveCaret();
            }
        }, handledEventsToo: true);
        ExpressionBox.AddHandler(TextInputEvent, (_, args) =>
        {
            if (args.Text is { } text && ExpressionBox.CaretIndex == ExpressionBox.Text?.Length && (DataContext as CalculatorViewModel)?.StartsAnew(text) == true)
            {
                ExpressionBox.SelectAll();
            }
        }, RoutingStrategies.Tunnel);
    }

    private void MoveCaret() => Dispatcher.UIThread.Post(
        () => ExpressionBox.CaretIndex = ExpressionBox.Text?.Length ?? 0, DispatcherPriority.Input);
}
