using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Core;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Users;
using TheSailOS.Desktop.Controls;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop;

/// <summary>What all parts of the desktop share.</summary>
public sealed partial class DesktopContext : ObservableObject
{
    private string _pictureFile = "";

    public DesktopContext(SystemRuntime runtime, IPowerControl power, IDesktopHost host)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        Runtime = runtime;
        Power = power;
        Host = host;
        SignIn = new SignInService(runtime.System);
        Apply(DefaultPreferences);
    }

    public SystemRuntime Runtime { get; }

    public IPowerControl Power { get; }

    public IDesktopHost Host { get; }

    public SignInService SignIn { get; }

    public Localizer Localizer { get; } = new();

    /// <summary>What the wallpaper shows.</summary>
    [ObservableProperty]
    public partial Backdrop? Backdrop { get; private set; }

    public TextSet Texts => Localizer.Current;

    /// <summary>For the login and for users who have not chosen anything yet.</summary>
    public DesktopPreferences DefaultPreferences => new() { Language = (InterfaceLanguage)Runtime.System.Settings["desktop.language"] };

    public void Apply(DesktopPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        Localizer.Language = preferences.Language;
        Host.Use(preferences);
        Bitmap? picture = preferences.Wallpaper == WallpaperScene.Picture && preferences.WallpaperFile == _pictureFile ? Backdrop?.Picture : null;
        Backdrop = new Backdrop(preferences.Wallpaper, preferences.Theme, preferences.Accent, picture);
    }

    /// <summary>Whether the wallpaper needs a picture that is not there yet.</summary>
    public bool IsPictureMissing => Backdrop is { Scene: WallpaperScene.Picture, Picture: null };

    /// <param name="file">The name in the preferences.</param>
    /// <param name="picture">What is in the file.</param>
    public void ShowPicture(string file, Bitmap picture)
    {
        if (IsPictureMissing)
        {
            _pictureFile = file;
            Backdrop = Backdrop! with { Picture = picture };
        }
    }

    /// <summary>
    /// Runs something slow, such as the check of a password, on a thread of its own, so that the screen does not
    /// stand still. Continues on the UI thread.
    /// </summary>
    public Task<T> RunAsync<T>(string processName, Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Runtime.Processes.Start(processName, Identity.SystemName, ProcessKind.Service, _ =>
        {
            try
            {
                completion.SetResult(work());
            }
#pragma warning disable CA1031 // It is thrown again where the result is awaited.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                completion.SetException(exception);
            }
        });
        return completion.Task;
    }
}
