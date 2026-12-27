using System.Collections.Immutable;
using System.Globalization;
using TheSailOS.Core.Input;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Settings;

/// <summary>
/// Settings of the whole system, kept in <c>/System/settings.db</c>. Every value has a safe range. Reading never waits
/// for the disk, because the desktop and the clock do it all the time.
/// </summary>
public sealed class SystemSettings
{
    /// <summary>About 60 years in seconds.</summary>
    internal const int MaximumClockCorrection = 2_000_000_000;

    private static readonly SailPath s_path = SailPath.Parse("/System/settings.db");

    private readonly DiskStore _store;
    private readonly RecordFile _file;
    private volatile ImmutableDictionary<string, int> _values = ImmutableDictionary.Create<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Raised with the user, the name and the old value right before a setting changes.</summary>
    internal event Action<string, string, int>? Changing;

    /// <summary>Raised with the name of a setting after it was saved, on the thread that has changed it.</summary>
    public event Action<string>? Changed;

    public SystemSettings(DiskStore store)
    {
        _store = store;
        _file = new RecordFile(store, s_path, "settings 1");
        foreach (string[] fields in _file.Load() ?? [])
        {
            if (fields.Length == 2
                && Find(fields[0]) is { } definition
                && int.TryParse(fields[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value)
                && value >= definition.Minimum
                && value <= definition.Maximum)
            {
                _values = _values.SetItem(definition.Name, value);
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
        new("sound.effects-volume", 100, 0, 100, "Loudness of notifications and reminders in percent of 'sound.volume'"),
        new("sound.card", 0, 0, 15, "Number of the sound card that plays, 0 for the first"),
        new("console.count", 3, 1, 6, "Consoles to log in at, Alt+F1 and so on; takes effect at the next start"),
        new("keyboard.layout", 0, 0, KeyboardLayouts.All.Count - 1, "Keyboard after a start: 0 English, 1 Russian, 2 Italian"),
        new("desktop.start", 1, 0, 1, "1 starts the desktop on the first console, 0 the shell; takes effect at the next start"),
        new("desktop.language", 0, 0, 2, "Language of the login screen and of new users: 0 English, 1 Russian, 2 Italian"),
        new("screen.width", 0, 0, 3840, "Width of the screen in pixels, 0 for the one it starts with; only some screens can be switched"),
        new("screen.height", 0, 0, 2400, "Height of the screen in pixels, 0 for the one it starts with"),
        new("desktop.lock-minutes", 10, 0, 240, "Minutes without input after which the desktop locks itself, 0 for never"),
        new("history.enabled", 1, 0, 1, "1 keeps earlier versions of files and settings"),
        new("history.max-mebibytes", 64, 1, 4096, "Room for earlier versions; the oldest go first"),
        new("history.max-days", 30, 1, 3650, "Days to keep earlier versions; the last 50 changes always stay"),
        new("history.max-file-mebibytes", 8, 1, 64, "Larger files have no earlier versions"),
        new("history.snapshot-hours", 24, 0, 720, "Hours between snapshots by themselves, 0 for never"),
        new("remote.local-only", 1, 0, 1, "1 lets only addresses of the local network in, 0 also the internet"),
        new("remote.idle-minutes", 30, 1, 720, "Minutes without anything happening after which a remote connection ends"),
        new("remote.telnet-port", 23, 1, 65535, "Port of the service 'telnet'"),
        new("remote.ftp-port", 21, 1, 65535, "Port of the service 'ftp'"),
        new("remote.ftp-encrypted", 1, 0, 1, "1 lets nobody in with FTP who does not encrypt the connection"),
        new("remote.web-port", 443, 1, 65535, "Port of the service 'web'"),
        new("remote.desktop-port", 8443, 1, 65535, "Port of the service 'desktop'"),
        new("remote.desktop-view-only", 0, 0, 1, "1 only shows the desktop in the browser, and nobody can touch it there"),
        new("time.zone-minutes", 0, -12 * 60, 14 * 60, "Difference of the time zone to UTC in minutes, without summer time"),
        new("time.zone-automatic", 1, 0, 1, "1 finds out the time zone if the hardware clock runs on local time, as in VMware; 0 after somebody has chosen one"),
        new("time.summer", 0, 0, 1, "1 adds the hour of summer time"),
        new("time.correction-seconds", 0, -MaximumClockCorrection, MaximumClockCorrection, "What the hardware clock is wrong by"),
    ];

    public int MinimumPasswordLength => this["password.min-length"];

    public int MaximumPasswordAgeDays => this["password.max-age-days"];

    public int MaximumLoginFailures => this["login.max-failures"];

    public int LockMinutes => this["login.lock-minutes"];

    public int MaximumLogKilobytes => this["log.max-kilobytes"];

    public int LogFiles => this["log.files"];

    public int ConsoleCount => this["console.count"];

    /// <summary>Whether the first console shows the desktop after a start.</summary>
    public bool StartsDesktop => this["desktop.start"] == 1;

    public int this[string name]
    {
        get
        {
            SettingDefinition definition = Find(name) ?? throw new ArgumentException($"There is no setting '{name}'.");
            return _values.GetValueOrDefault(definition.Name, definition.Default);
        }
    }

    /// <param name="name">The setting.</param>
    /// <param name="value">Its new value.</param>
    /// <param name="user">Who has decided it, for the history.</param>
    public void Set(string name, int value, string user = Identity.SystemName)
    {
        SettingDefinition definition = Find(name) ?? throw new ArgumentException($"There is no setting '{name}'.");
        if (value < definition.Minimum || value > definition.Maximum)
        {
            throw new ArgumentException($"{definition.Name} must be between {definition.Minimum} and {definition.Maximum}.");
        }

        lock (_store.SyncRoot)
        {
            if (this[definition.Name] != value)
            {
                Changing?.Invoke(user, definition.Name, this[definition.Name]);
            }

            ImmutableDictionary<string, int> changed = _values.SetItem(definition.Name, value);
            _file.Save(changed
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new[] { pair.Key, pair.Value.ToString(CultureInfo.InvariantCulture) }));
            _values = changed;
        }

        Changed?.Invoke(definition.Name);
    }

    private static SettingDefinition? Find(string name) =>
        Definitions.FirstOrDefault(definition => definition.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
