using Avalonia.Controls;
using Avalonia.Input;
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
    }

    private void MoveCaret() => Dispatcher.UIThread.Post(
        () => ExpressionBox.CaretIndex = ExpressionBox.Text?.Length ?? 0, DispatcherPriority.Input);
}
