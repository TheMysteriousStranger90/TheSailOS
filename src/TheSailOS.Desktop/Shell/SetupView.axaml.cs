using Avalonia.Controls;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Shell;

public sealed partial class SetupView : UserControl
{
    public SetupView()
    {
        InitializeComponent();

        // With one disk its name can be typed at once, otherwise one has to be chosen first.
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => (TypedBox.IsEffectivelyVisible ? TypedBox : (Control)GoOnButton).Focus(), DispatcherPriority.Input);
    }
}
