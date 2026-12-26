using Avalonia.Input;
using TheSailOS.Desktop.Apps.Common;

namespace TheSailOS.Desktop.Apps.Terminal;

public sealed partial class TerminalWindow : TabbedView
{
    public TerminalWindow() => InitializeComponent();

    protected override KeyModifiers Modifiers => KeyModifiers.Control | KeyModifiers.Shift;
}
