using Avalonia.Controls;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Shell;

public sealed partial class SignInView : UserControl
{
    public SignInView()
    {
        InitializeComponent();

        // After the bindings have decided which fields there are.
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(FocusFirst, DispatcherPriority.Input);
    }

    private void FocusFirst()
    {
        Control first = NameBox.IsVisible ? NameBox : PasswordBox.IsVisible ? PasswordBox : SubmitButton;
        first.Focus();
    }
}
