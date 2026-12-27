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

    public bool IsFullScreen => Window.Placement == WindowPlacement.FullScreen;

    /// <summary>A window that fills the screen shows its title bar only while the mouse is at the upper edge.</summary>
    public bool HasTitle => !IsFullScreen || IsReached;

    /// <summary>The mouse is at the upper edge of the screen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTitle))]
    public partial bool IsReached { get; set; }

    public string MaximizeIcon => IsMaximized || IsFullScreen ? "Restore" : "Maximize";

    public string MaximizeText => IsMaximized || IsFullScreen ? L.Current.Restore : L.Current.Maximize;

    /// <summary>For the menu of the title bar: the whole screen, and the virtual desktops it can go to.</summary>
    public IReadOnlyList<WorkspaceChoice> OtherDesktops =>
    [
        new WorkspaceChoice(L.Current.FullScreen, new RelayCommand(ToggleFullScreen)),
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
        OnPropertyChanged(nameof(IsFullScreen));
        OnPropertyChanged(nameof(HasTitle));
        OnPropertyChanged(nameof(MaximizeIcon));
        OnPropertyChanged(nameof(MaximizeText));
    }

    [RelayCommand]
    private void Minimize() => Manager.Minimize(Window);

    [RelayCommand]
    private void ToggleMaximized()
    {
        if (IsFullScreen)
        {
            ToggleFullScreen();
        }
        else
        {
            Manager.ToggleMaximized(Window);
        }
    }

    private void ToggleFullScreen()
    {
        IsReached = false;
        _desktop.ToggleFullScreen(Window);
    }

    [RelayCommand]
    private Task<bool> CloseAsync() => _desktop.CloseAsync(this);
}
