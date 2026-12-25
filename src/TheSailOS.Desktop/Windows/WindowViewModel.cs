using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Windowing;
using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Windows;

/// <summary>A window with an application in it.</summary>
public sealed partial class WindowViewModel(WindowManager manager, ManagedWindow window, AppDefinition app, object content, Localizer localizer) : ObservableObject
{
    public Localizer L => localizer;

    public WindowManager Manager => manager;

    public ManagedWindow Window => window;

    public AppDefinition App => app;

    public object Content => content;

    public string Icon => app.Icon;

    public string Title => app.Title(localizer.Current);

    public bool IsActive => manager.Active == window;

    public bool IsMaximized => window.Placement == WindowPlacement.Maximized;

    public string MaximizeIcon => IsMaximized ? "Restore" : "Maximize";

    public string MaximizeText => IsMaximized ? localizer.Current.Restore : localizer.Current.Maximize;

    /// <summary>The virtual desktops it can go to, for the menu of the title bar.</summary>
    public IReadOnlyList<WorkspaceChoice> OtherDesktops =>
    [
        .. Enumerable.Range(0, WindowManager.WorkspaceCount)
            .Where(number => number != window.Workspace)
            .Select(number => new WorkspaceChoice(
                TextSet.Format(localizer.Current.MoveToDesktop, number + 1),
                new RelayCommand(() => manager.MoveToWorkspace(window, number)))),
    ];

    /// <summary>The manager or the language has changed something.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsMaximized));
        OnPropertyChanged(nameof(MaximizeIcon));
        OnPropertyChanged(nameof(MaximizeText));
    }

    [RelayCommand]
    private void Minimize() => manager.Minimize(window);

    [RelayCommand]
    private void ToggleMaximized() => manager.ToggleMaximized(window);

    [RelayCommand]
    private void Close() => manager.Close(window);
}
