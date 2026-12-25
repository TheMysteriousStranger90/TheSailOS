using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Panels;

public sealed partial class SessionPanelViewModel(DesktopContext context, DesktopViewModel desktop) : PanelViewModel(context)
{
    public override string Id => "session";

    public string UserName => desktop.Session.UserName;

    public bool HasTextConsole => Context.Host.HasTextConsole;

    [RelayCommand]
    private void Lock() => desktop.Lock();

    [RelayCommand]
    private Task LogOutAsync() => desktop.LogOutAsync();

    [RelayCommand]
    private Task RestartAsync() => desktop.TurnOffAsync(isRestart: true);

    [RelayCommand]
    private Task ShutDownAsync() => desktop.TurnOffAsync(isRestart: false);

    [RelayCommand]
    private void ShowTextConsole() => desktop.ShowTextConsole();
}
