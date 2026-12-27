using Avalonia.Threading;
using TheSailOS.Core.Consoles;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Terminal;

/// <summary>One shell with its screen.</summary>
public sealed class TerminalTab
{
    /// <summary>Until the view knows how much room there is.</summary>
    private const int InitialWidth = 80;
    private const int InitialHeight = 24;

    /// <param name="desktop">Whose session it is.</param>
    /// <param name="ended">Called on the UI thread when the shell has ended.</param>
    /// <param name="directory">Where to begin, or <see langword="null"/> for the home directory.</param>
    public TerminalTab(DesktopViewModel desktop, Action<TerminalTab> ended, SailPath? directory)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        Screen = new TerminalScreen(InitialWidth, InitialHeight);
        Session = new TerminalSession(desktop.Context.Runtime, desktop.Session.UserName, Screen, desktop.Context.Host.Log);
        Session.Ended += () => Dispatcher.UIThread.Post(() => ended(this));
        Session.Start(directory);
    }

    public TerminalScreen Screen { get; }

    public TerminalSession Session { get; }
}
