using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Terminal;

/// <summary>Shells in tabs.</summary>
public sealed class TerminalViewModel : TabbedViewModel, IFileApp, ITitled, ICloseGuard, IRefreshable, IDisposable
{
    public TerminalViewModel(DesktopViewModel desktop)
        : base(desktop) => AddTab();

    public string? WindowTitle => (Current as TerminalTab)?.Session.DisplayDirectory is { Length: > 0 } directory ? directory : null;

    /// <summary>Begins in a directory, in the first tab if nothing has happened there yet.</summary>
    public void Open(SailPath path)
    {
        if (Tabs is [var first])
        {
            // Another tab before this one closes: the window ends with the last.
            Add(path);
            Remove(first);
        }
        else
        {
            Add(path);
        }
    }

    public async Task<bool> CanCloseAsync()
    {
        foreach (TabHeader tab in Tabs.ToArray())
        {
            if (!await CanCloseAsync(tab.Content))
            {
                return false;
            }
        }

        return true;
    }

    public void Refresh()
    {
        RefreshTabs();
        OnPropertyChanged(nameof(WindowTitle));
    }

    public void Dispose()
    {
        foreach (TabHeader tab in Tabs)
        {
            ((TerminalTab)tab.Content).Session.Close();
        }
    }

    protected override void AddTab() => Add(directory: null);

    /// <summary>A command that is running ends with its tab.</summary>
    protected override Task<bool> CanCloseAsync(object content) =>
        ((TerminalTab)content).Session.IsBusy
            ? Desktop.Root.AskAsync(L.Current.Apps.CommandRunning, L.Current.Apps.CommandWillEnd, L.Current.Close)
            : Task.FromResult(true);

    protected override void OnRemoved(object content) => ((TerminalTab)content).Session.Close();

    private void Add(SailPath? directory)
    {
        var tab = new TerminalTab(Desktop, OnEnded, directory);
        Add(tab, () => tab.Session.DisplayDirectory is { Length: > 0 } shown ? shown : L.Current.Apps.Terminal);
        Refresh();
    }

    /// <summary>The user has typed <c>exit</c>.</summary>
    private void OnEnded(TerminalTab tab)
    {
        if (Tabs.FirstOrDefault(header => header.Content == tab) is { } header)
        {
            Remove(header);
        }
    }
}
