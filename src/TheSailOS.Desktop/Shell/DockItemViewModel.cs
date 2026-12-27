using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>An application in the dock.</summary>
public sealed partial class DockItemViewModel(DesktopViewModel desktop, AppDefinition app, Localizer localizer) : ObservableObject
{
    public AppDefinition App => app;

    public string Id => app.Id;

    public string Icon => app.Icon;

    public string Title => app.Title(localizer.Current);

    /// <summary>The mark under the icon.</summary>
    public bool IsOpen => desktop.Manager.Windows.Any(window => window.AppId == app.Id);

    public bool IsPinned => desktop.PinnedApps.Contains(app.Id);

    public string PinText => IsPinned ? localizer.Current.Unpin : localizer.Current.Pin;

    public string CloseText => localizer.Current.CloseWindows;

    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsOpen));
        OnPropertyChanged(nameof(IsPinned));
        OnPropertyChanged(nameof(PinText));
        OnPropertyChanged(nameof(CloseText));
    }

    [RelayCommand]
    private void Open() => desktop.ShowApplication(app);

    [RelayCommand]
    private void TogglePinned() => desktop.TogglePinned(app);

    [RelayCommand]
    private void CloseWindows() => desktop.CloseWindows(app);
}
