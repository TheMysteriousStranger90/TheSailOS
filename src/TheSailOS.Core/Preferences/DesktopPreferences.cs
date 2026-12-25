namespace TheSailOS.Core.Preferences;

/// <summary>How one user likes the desktop.</summary>
public sealed record DesktopPreferences
{
    public static (int Minimum, int Maximum) ScaleRange => (100, 200);

    public InterfaceLanguage Language { get; init; }

    /// <summary>The dark colours; the light ones otherwise.</summary>
    public bool IsNight { get; init; } = true;

    /// <summary>The size of everything in percent.</summary>
    public int Scale { get; init; } = 100;

    /// <summary>Do not disturb.</summary>
    public bool IsQuiet { get; init; }

    /// <summary>The applications in the dock in their order, or <see langword="null"/> for the usual ones.</summary>
    public IReadOnlyList<string>? Dock { get; init; }
}
