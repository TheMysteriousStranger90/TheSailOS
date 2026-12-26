using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Windowing;
using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Windows;

/// <summary>A window with an application in it.</summary>
public sealed partial class WindowViewModel : ObservableObject
{
    private readonly DesktopViewModel _desktop;

    public WindowViewModel(DesktopViewModel desktop, ManagedWindow window, AppDefinition app, object content)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        _desktop = desktop;
        Window = window;
        App = app;
        Content = content;
        if (content is ITitled titled)
        {
            // Both end together.
            titled.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName is null or "" or nameof(ITitled.WindowTitle))
                {
                    OnPropertyChanged(nameof(Title));
                }
            };
        }
    }

    public Localizer L => _desktop.L;

    public WindowManager Manager => _desktop.Manager;

    public ManagedWindow Window { get; }

    public AppDefinition App { get; }

    public object Content { get; }

    public string Icon => App.Icon;

    public string Title => (Content as ITitled)?.WindowTitle is { } title ? $"{title} – {App.Title(L.Current)}" : App.Title(L.Current);

    public bool IsActive => Manager.Active == Window;

    public bool IsMaximized => Window.Placement == WindowPlacement.Maximized;

    public string MaximizeIcon => IsMaximized ? "Restore" : "Maximize";

    public string MaximizeText => IsMaximized ? L.Current.Restore : L.Current.Maximize;

    /// <summary>The virtual desktops it can go to, for the menu of the title bar.</summary>
    public IReadOnlyList<WorkspaceChoice> OtherDesktops =>
    [
        .. Enumerable.Range(0, WindowManager.WorkspaceCount)
            .Where(number => number != Window.Workspace)
            .Select(number => new WorkspaceChoice(
                TextSet.Format(L.Current.MoveToDesktop, number + 1),
                new RelayCommand(() => Manager.MoveToWorkspace(Window, number)))),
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
    private void Minimize() => Manager.Minimize(Window);

    [RelayCommand]
    private void ToggleMaximized() => Manager.ToggleMaximized(Window);

    [RelayCommand]
    private Task<bool> CloseAsync() => _desktop.CloseAsync(this);
}
