using Avalonia.Controls;

namespace TheSailOS.Desktop.Shell;

public sealed partial class DesktopView : UserControl
{
    public DesktopView()
    {
        InitializeComponent();
        Outside.PointerPressed += (_, _) => (DataContext as DesktopViewModel)?.CloseAll();
    }
}
