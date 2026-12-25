using System.Globalization;
using TheSailOS.Core.Input;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Settings;

/// <summary>Settings of the whole system, kept in <c>/System/settings.db</c>. Every value has a safe range.</summary>
public sealed class SystemSettings
{
    private static readonly SailPath s_path = SailPath.Parse("/System/settings.db");

    private readonly DiskStore _store;
    private readonly RecordFile _file;
    private readonly Dictionary<string, int> _values = new(StringComparer.OrdinalIgnoreCase);

    public SystemSettings(DiskStore store)
    {
        _store = store;
        _file = new RecordFile(store, s_path, "settings 1");
        foreach (string[] fields in _file.Load() ?? [])
        {
            if (fields.Length == 2
                && Find(fields[0]) is { } definition
                && int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                && value >= definition.Minimum
                && value <= definition.Maximum)
            {
                _values[definition.Name] = value;
            }
        }
    }

    public static IReadOnlyList<SettingDefinition> Definitions { get; } =
    [
        new("password.min-length", 8, 8, 64, "Shortest password allowed"),
        new("password.max-age-days", 0, 0, 3650, "Days until a password must be changed, 0 for never"),
        new("login.max-failures", 5, 3, 20, "Wrong passwords before an account is locked"),
        new("login.lock-minutes", 1, 1, 1440, "First lock in minutes; each further one is twice as long"),
        new("log.max-kilobytes", 256, 16, 16384, "Size at which the event log starts a new file"),
        new("log.files", 4, 1, 20, "Older event log files to keep"),
        new("sound.volume", 60, 0, 100, "Loudness in percent; the command 'volume' changes it too"),
        new("console.count", 3, 1, 6, "Consoles to log in at, Alt+F1 and so on; takes effect at the next start"),
        new("keyboard.layout", 0, 0, KeyboardLayouts.All.Count - 1, "Keyboard after a start: 0 English, 1 Russian, 2 Italian"),
    ];

    public int MinimumPasswordLength => this["password.min-length"];

    public int MaximumPasswordAgeDays => this["password.max-age-days"];

    public int MaximumLoginFailures => this["login.max-failures"];

    public int LockMinutes => this["login.lock-minutes"];

    public int MaximumLogKilobytes => this["log.max-kilobytes"];

    public int LogFiles => this["log.files"];

    public int ConsoleCount => this["console.count"];

    public int this[string name]
    {
        get
        {
            SettingDefinition definition = Find(name) ?? throw new ArgumentException($"There is no setting '{name}'.");
            lock (_store.SyncRoot)
            {
                return _values.GetValueOrDefault(definition.Name, definition.Default);
            }
        }
    }

    public void Set(string name, int value)
    {
        SettingDefinition definition = Find(name) ?? throw new ArgumentException($"There is no setting '{name}'.");
        if (value < definition.Minimum || value > definition.Maximum)
        {
            throw new ArgumentException($"{definition.Name} must be between {definition.Minimum} and {definition.Maximum}.");
        }

        lock (_store.SyncRoot)
        {
            _values[definition.Name] = value;
            _file.Save(_values
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new[] { pair.Key, pair.Value.ToString(CultureInfo.InvariantCulture) }));
        }
    }

    private static SettingDefinition? Find(string name) =>
        Definitions.FirstOrDefault(definition => definition.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
