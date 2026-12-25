using Avalonia.Controls;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Shell;

public sealed partial class DialogView : UserControl
{
    public DialogView()
    {
        InitializeComponent();

        // After the bindings have decided which fields there are.
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(FocusFirst, DispatcherPriority.Input);
    }

    private void FocusFirst()
    {
        Control first = NameBox.IsVisible ? NameBox : AcceptButton;
        first.Focus();
    }
}
