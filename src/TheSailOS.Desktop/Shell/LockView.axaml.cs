using Avalonia.Controls;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Shell;

public sealed partial class LockView : UserControl
{
    public LockView()
    {
        InitializeComponent();

        // After the bindings have decided which fields there are.
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(FocusFirst, DispatcherPriority.Input);
    }

    private void FocusFirst()
    {
        Control first = PasswordBox.IsVisible ? PasswordBox : UnlockButton;
        first.Focus();
    }
}
