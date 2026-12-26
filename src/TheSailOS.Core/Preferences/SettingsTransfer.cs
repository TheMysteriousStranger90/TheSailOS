using System.Globalization;
using System.Text;
using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Preferences;

/// <summary>
/// Moves settings to another machine: a text with the preferences of a user and the settings of the system. There
/// are no accounts, passwords or addresses in it.
/// </summary>
public static class SettingsTransfer
{
    private const string Header = "# TheSailOS settings 1";
    private const string SystemPrefix = "system.";

    /// <summary>What belongs to one machine and makes no sense on another.</summary>
    private static readonly string[] s_local = ["time.correction-seconds"];

    public static string Export(DesktopPreferences preferences, SystemSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var text = new StringBuilder();
        text.Append(Header).Append('\n').Append(PreferencesText.Format(preferences));
        foreach (SettingDefinition definition in SystemSettings.Definitions.Where(definition => !s_local.Contains(definition.Name)))
        {
            text.Append(CultureInfo.InvariantCulture, $"{SystemPrefix}{definition.Name}={settings[definition.Name]}\n");
        }

        return text.ToString();
    }

    /// <param name="text">What <see cref="Export"/> has written.</param>
    /// <param name="current">The preferences now; what the text does not say stays.</param>
    /// <param name="settings">The settings now.</param>
    /// <returns>The new preferences, and those settings of the system that differ.</returns>
    /// <exception cref="InvalidDataException">The text is something else.</exception>
    public static (DesktopPreferences Preferences, IReadOnlyDictionary<string, int> System) Import(
        string text, DesktopPreferences current, SystemSettings settings)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(settings);
        if (!text.StartsWith(Header, StringComparison.Ordinal))
        {
            throw new InvalidDataException("This file does not contain settings of TheSailOS.");
        }

        var changes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach ((string name, string value) in PreferencesText.ReadLines(text))
        {
            if (name.StartsWith(SystemPrefix, StringComparison.Ordinal)
                && SystemSettings.Definitions.FirstOrDefault(definition => definition.Name == name[SystemPrefix.Length..]) is { } definition
                && !s_local.Contains(definition.Name)
                && int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number)
                && number >= definition.Minimum
                && number <= definition.Maximum
                && number != settings[definition.Name])
            {
                changes[definition.Name] = number;
            }
        }

        return (PreferencesText.Parse(text, current), changes);
    }
}
