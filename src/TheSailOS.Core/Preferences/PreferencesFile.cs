using System.Globalization;
using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Preferences;

/// <summary>
/// Keeps the preferences in <c>~/.desktop</c>, one <c>name=value</c> for each line, with the rights of the user.
/// The user may edit the file, so whatever is wrong in it counts as not set.
/// </summary>
public sealed class PreferencesFile(FileService files)
{
    private const string Path = "~/.desktop";

    /// <param name="session">The user.</param>
    /// <param name="defaults">Used for everything the file does not say.</param>
    public DesktopPreferences Load(ShellSession session, DesktopPreferences defaults)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(defaults);

        if (!UserShellFiles.Exists(files, session, Path))
        {
            return defaults;
        }

        string text;
        try
        {
            text = Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, session.Resolve(Path)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return defaults;
        }

        DesktopPreferences result = defaults;
        foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries))
        {
            int separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0)
            {
                result = Apply(result, line[..separator].Trim(), line[(separator + 1)..].Trim());
            }
        }

        return result;
    }

    /// <exception cref="IOException">The volume is full.</exception>
    public void Save(ShellSession session, DesktopPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(preferences);

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"language={preferences.Language.ToString().ToLowerInvariant()}\n");
        text.Append(CultureInfo.InvariantCulture, $"night={(preferences.IsNight ? "yes" : "no")}\n");
        text.Append(CultureInfo.InvariantCulture, $"scale={preferences.Scale}\n");
        text.Append(CultureInfo.InvariantCulture, $"quiet={(preferences.IsQuiet ? "yes" : "no")}\n");
        if (preferences.Dock is { } dock)
        {
            text.Append(CultureInfo.InvariantCulture, $"dock={string.Join(' ', dock)}\n");
        }

        files.WriteAllBytes(session.Identity, session.Resolve(Path), Encoding.UTF8.GetBytes(text.ToString()));
    }

    private static DesktopPreferences Apply(DesktopPreferences preferences, string name, string value)
    {
        switch (name)
        {
            case "language":
                foreach (InterfaceLanguage language in Enum.GetValues<InterfaceLanguage>())
                {
                    if (language.ToString().Equals(value, StringComparison.OrdinalIgnoreCase))
                    {
                        return preferences with { Language = language };
                    }
                }

                return preferences;

            case "night":
                return preferences with { IsNight = ReadFlag(value, preferences.IsNight) };

            case "quiet":
                return preferences with { IsQuiet = ReadFlag(value, preferences.IsQuiet) };

            case "scale" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int scale)
                && scale >= DesktopPreferences.ScaleRange.Minimum && scale <= DesktopPreferences.ScaleRange.Maximum:
                return preferences with { Scale = scale };

            case "dock":
                return preferences with { Dock = value.Split(' ', StringSplitOptions.RemoveEmptyEntries) };

            default:
                return preferences;
        }
    }

    private static bool ReadFlag(string value, bool fallback) => value switch
    {
        "yes" => true,
        "no" => false,
        _ => fallback,
    };
}
