namespace TheSailOS.Core.Preferences;

/// <summary>How one user likes the desktop. <see cref="PreferencesText"/> has the names under which it is kept.</summary>
public sealed record DesktopPreferences
{
    public static (int Minimum, int Maximum) ScaleRange => (100, 200);

    /// <summary>Slower than 100 % would lose small movements, because Cosmos counts whole pixels.</summary>
    public static (int Minimum, int Maximum) MouseSpeedRange => (100, 300);

    public static (int Minimum, int Maximum) PointerSizeRange => (100, 300);

    public static (int Minimum, int Maximum) NotificationSecondsRange => (3, 30);

    public InterfaceLanguage Language { get; init; }

    public DesktopTheme Theme { get; init; }

    public AccentColor Accent { get; init; }

    /// <summary>The size of everything in percent.</summary>
    public int Scale { get; init; } = 100;

    public WallpaperScene Wallpaper { get; init; }

    /// <summary>The path of the own picture; it is kept when another wallpaper is chosen.</summary>
    public string WallpaperFile { get; init; } = "";

    /// <summary>How fast the pointer moves, in percent.</summary>
    public int MouseSpeed { get; init; } = 100;

    /// <summary>The right button does what the left one usually does.</summary>
    public bool IsLeftHanded { get; init; }

    /// <summary>The content follows the finger, as on a touch screen.</summary>
    public bool IsScrollReversed { get; init; }

    /// <summary>The size of the pointer in percent, in addition to <see cref="Scale"/>.</summary>
    public int PointerSize { get; init; } = 100;

    /// <summary>Do not disturb.</summary>
    public bool IsQuiet { get; init; }

    public bool HasNotificationSound { get; init; }

    /// <summary>How long a new notification is shown.</summary>
    public int NotificationSeconds { get; init; } = 6;

    /// <summary>1:05 PM instead of 13:05.</summary>
    public bool Uses12Hours { get; init; }

    public bool ShowsSeconds { get; init; }

    public bool ShowsDate { get; init; } = true;

    /// <summary>The browser remembers which pages were seen.</summary>
    public bool KeepsVisits { get; init; } = true;

    /// <summary>Whether cookies are kept after the session. Without that every site forgets the user with the log out.</summary>
    public bool KeepsCookies { get; init; } = true;

    /// <summary>Whether the browser runs the scripts of pages.</summary>
    public bool RunsScripts { get; init; } = true;

    /// <summary>The applications in the dock in their order, or <see langword="null"/> for the usual ones.</summary>
    public IReadOnlyList<string>? Dock { get; init; }

    /// <summary>The applications that open after the login.</summary>
    public IReadOnlyList<string> StartApps { get; init; } = [];
}
