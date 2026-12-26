using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>An application with tabs. The window closes with the last one.</summary>
public abstract partial class TabbedViewModel(DesktopViewModel desktop) : ObservableObject
{
    private const int MaximumTabs = 8;

    public Localizer L => desktop.L;

    public ObservableCollection<TabHeader> Tabs { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Current))]
    public partial TabHeader? Selected { get; private set; }

    /// <summary>What the chosen tab shows.</summary>
    public object? Current => Selected?.Content;

    public bool HasRoom => Tabs.Count < MaximumTabs;

    protected DesktopViewModel Desktop => desktop;

    public void Select(TabHeader tab)
    {
        Selected = tab;
        RefreshTabs();
    }

    /// <summary>The next tab, or the one before.</summary>
    public void Move(int step)
    {
        if (Selected is { } selected)
        {
            Select(Tabs[(Tabs.IndexOf(selected) + step + Tabs.Count) % Tabs.Count]);
        }
    }

    public async Task CloseAsync(TabHeader tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        if (await CanCloseAsync(tab.Content))
        {
            Remove(tab);
        }
    }

    [RelayCommand]
    public Task CloseCurrentAsync() => Selected is { } selected ? CloseAsync(selected) : Task.CompletedTask;

    protected void RefreshTabs()
    {
        foreach (TabHeader tab in Tabs)
        {
            tab.Refresh();
        }
    }

    protected void Add(object content, Func<string> title)
    {
        var tab = new TabHeader(this, content, title);
        Tabs.Add(tab);
        OnPropertyChanged(nameof(HasRoom));
        Select(tab);
    }

    protected void Remove(TabHeader tab)
    {
        ArgumentNullException.ThrowIfNull(tab);

        int index = Tabs.IndexOf(tab);
        if (index < 0)
        {
            return;
        }

        Tabs.RemoveAt(index);
        OnPropertyChanged(nameof(HasRoom));
        OnRemoved(tab.Content);
        if (Tabs.Count == 0)
        {
            desktop.CloseWindowOf(this);
        }
        else if (Selected == tab)
        {
            Select(Tabs[Math.Min(index, Tabs.Count - 1)]);
        }
    }

    protected virtual Task<bool> CanCloseAsync(object content) => Task.FromResult(true);

    protected virtual void OnRemoved(object content)
    {
    }

    [RelayCommand]
    protected abstract void AddTab();
}
