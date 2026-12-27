using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications.Web.Scripts;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Packages.Ui;
using TheSailOS.Desktop.Apps.Browser;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;
using TheSailOS.Desktop.Theme;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>The window of a package. The package runs in a process of its own; this brings its wishes to the thread that draws.</summary>
public sealed partial class PackageAppViewModel : ObservableObject, IAppHost, ITitled, IDisposable
{
    private readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new SynchronizationContext();
    private readonly DesktopViewModel _desktop;
    private readonly string _name;
    private PackageApp? _app;
    private readonly bool _isDark;
    private bool _isClosed;

    public PackageAppViewModel(DesktopViewModel desktop, string name)
    {
        ArgumentNullException.ThrowIfNull(desktop);
        _desktop = desktop;
        _name = name;
        _isDark = ThemePalette.Get(desktop.Preferences.Theme, desktop.Preferences.Accent).IsDark;
        _ = StartAsync();
    }

    /// <summary>A part of the window should get the keys.</summary>
    public event Action<int>? FocusRequested;

    public Localizer L => _desktop.L;

    [ObservableProperty]
    public partial AppElement? Root { get; private set; }

    [ObservableProperty]
    public partial string? WindowTitle { get; private set; }

    /// <summary>A mistake of the package, or the last line it has printed.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial PageQuestionViewModel? Question { get; private set; }

    bool IAppHost.IsDark => _isDark;

    /// <summary>Whether the package has nothing to do now.</summary>
    internal bool IsIdle => _app?.IsIdle != false;

    public void Dispose()
    {
        _isClosed = true;
        _app?.Dispose();
        Question?.Refuse();
    }

    /// <summary>Something has happened in the window.</summary>
    internal void Post(string kind, int id, params object[] values) => _app?.Post(kind, id, values);

    [RelayCommand]
    public void CloseMessage() => Message = null;

    void IAppHost.Show(AppElement root) => Tell(() => Root = root);

    void IAppHost.SetTitle(string title) => Tell(() => WindowTitle = title.Length > 0 ? title : null);

    void IAppHost.Focus(int id) => Tell(() => FocusRequested?.Invoke(id));

    void IAppHost.Report(string message) => Tell(() => Message = message);

    void IAppHost.Close(string? message) => Tell(() =>
    {
        if (message is not null)
        {
            _desktop.Context.Host.Log("desktop package ended with an error");
            _desktop.Notifications.Add(TextSet.Format(L.Current.Apps.PackageEnded, _name, message), isImportant: true);
        }

        _desktop.CloseWindowOf(this);
    });

    string? IAppHost.Ask(PageQuestion question, CancellationToken cancellation)
    {
        var answer = new PageAnswer();
        using CancellationTokenRegistration registration = cancellation.Register(() => answer.Give(null));
        Tell(() => Question = new PageQuestionViewModel(L, _name, question, text =>
        {
            Question = null;
            answer.Give(text);
        }));
        return answer.Wait();
    }

    private async Task StartAsync()
    {
        try
        {
            InstalledPackage? package = await _desktop.Context.RunAsync("package", () => _desktop.Context.Runtime.Packages.Find(_desktop.Session, _name));
            if (_isClosed)
            {
                return;
            }

            if (package is null)
            {
                throw new InvalidOperationException(TextSet.Format(L.Current.Apps.PackageGone, _name));
            }

            _app = new PackageApp(_desktop.Context.Runtime, _desktop.Session, package, this);
            _app.Start();
            _desktop.Context.Host.Log("desktop package started");
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _desktop.Notifications.Add(exception.Message, isImportant: true);
            _desktop.CloseWindowOf(this);
        }
    }

    private void Tell(Action action) => _ui.Post(
        _ =>
        {
            if (!_isClosed)
            {
                action();
            }
        },
        null);
}
