using System.Globalization;
using System.Text;

namespace TheSailOS.Core.Preferences;

/// <summary>
/// Preferences as text, one <c>name=value</c> for each line. Users may edit it, so whatever is unknown or out of
/// range counts as not set.
/// </summary>
public static class PreferencesText
{
    public static string Format(DesktopPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        var text = new StringBuilder();
        Add("language", Name(preferences.Language));
        Add("theme", Name(preferences.Theme));
        Add("accent", Name(preferences.Accent));
        Add("scale", Number(preferences.Scale));
        Add("wallpaper", Name(preferences.Wallpaper));
        Add("wallpaper-file", preferences.WallpaperFile);
        Add("mouse-speed", Number(preferences.MouseSpeed));
        Add("left-handed", Flag(preferences.IsLeftHanded));
        Add("scroll-reversed", Flag(preferences.IsScrollReversed));
        Add("pointer-size", Number(preferences.PointerSize));
        Add("quiet", Flag(preferences.IsQuiet));
        Add("notification-sound", Flag(preferences.HasNotificationSound));
        Add("keep-visits", Flag(preferences.KeepsVisits));
        Add("keep-cookies", Flag(preferences.KeepsCookies));
        Add("run-scripts", Flag(preferences.RunsScripts));
        Add("notification-seconds", Number(preferences.NotificationSeconds));
        Add("12-hours", Flag(preferences.Uses12Hours));
        Add("seconds", Flag(preferences.ShowsSeconds));
        Add("date", Flag(preferences.ShowsDate));
        if (preferences.Dock is { } dock)
        {
            Add("dock", string.Join(' ', dock));
        }

        Add("start", string.Join(' ', preferences.StartApps));
        return text.ToString();

        void Add(string name, string value) => text.Append(name).Append('=').Append(value).Append('\n');
    }

    /// <param name="text">The lines.</param>
    /// <param name="defaults">Used for everything the text does not say.</param>
    public static DesktopPreferences Parse(string text, DesktopPreferences defaults)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        return ReadLines(text).Aggregate(defaults, static (preferences, line) => Apply(preferences, line.Name, line.Value));
    }

    /// <summary>The values by their names, without a look at what they mean.</summary>
    public static Dictionary<string, string> ReadValues(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string name, string value) in ReadLines(text))
        {
            values[name] = value;
        }

        return values;
    }

    internal static IEnumerable<(string Name, string Value)> ReadLines(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries))
        {
            int separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0 && line[0] != '#')
            {
                yield return (line[..separator].Trim(), line[(separator + 1)..].Trim());
            }
        }
    }

    private static DesktopPreferences Apply(DesktopPreferences old, string name, string value) => name switch
    {
        "language" => old with { Language = Read(value, old.Language) },
        "theme" => old with { Theme = Read(value, old.Theme) },

        // The file of version 1.0.0-alpha.1 before there were three themes.
        "night" => old with { Theme = Read(value, old.Theme == DesktopTheme.Night) ? DesktopTheme.Night : DesktopTheme.Day },
        "accent" => old with { Accent = Read(value, old.Accent) },
        "scale" => old with { Scale = Read(value, DesktopPreferences.ScaleRange, old.Scale) },
        "wallpaper" => old with { Wallpaper = Read(value, old.Wallpaper) },
        "wallpaper-file" => old with { WallpaperFile = value },
        "mouse-speed" => old with { MouseSpeed = Read(value, DesktopPreferences.MouseSpeedRange, old.MouseSpeed) },
        "left-handed" => old with { IsLeftHanded = Read(value, old.IsLeftHanded) },
        "scroll-reversed" => old with { IsScrollReversed = Read(value, old.IsScrollReversed) },
        "pointer-size" => old with { PointerSize = Read(value, DesktopPreferences.PointerSizeRange, old.PointerSize) },
        "quiet" => old with { IsQuiet = Read(value, old.IsQuiet) },
        "notification-sound" => old with { HasNotificationSound = Read(value, old.HasNotificationSound) },
        "keep-visits" => old with { KeepsVisits = Read(value, old.KeepsVisits) },
        "keep-cookies" => old with { KeepsCookies = Read(value, old.KeepsCookies) },
        "run-scripts" => old with { RunsScripts = Read(value, old.RunsScripts) },
        "notification-seconds" => old with { NotificationSeconds = Read(value, DesktopPreferences.NotificationSecondsRange, old.NotificationSeconds) },
        "12-hours" => old with { Uses12Hours = Read(value, old.Uses12Hours) },
        "seconds" => old with { ShowsSeconds = Read(value, old.ShowsSeconds) },
        "date" => old with { ShowsDate = Read(value, old.ShowsDate) },
        "dock" => old with { Dock = Words(value) },
        "start" => old with { StartApps = Words(value) },
        _ => old,
    };

    private static string Name<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "yes" : "no";

    private static string[] Words(string value) => value.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>By name only: <see cref="Enum.TryParse{TEnum}(string, out TEnum)"/> would also take any number.</summary>
    private static T Read<T>(string value, T fallback)
        where T : struct, Enum
    {
        foreach (T candidate in Enum.GetValues<T>())
        {
            if (candidate.ToString().Equals(value, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return fallback;
    }

    private static int Read(string value, (int Minimum, int Maximum) range, int fallback) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= range.Minimum && number <= range.Maximum
            ? number
            : fallback;

    private static bool Read(string value, bool fallback) => value switch
    {
        "yes" => true,
        "no" => false,
        _ => fallback,
    };
}
