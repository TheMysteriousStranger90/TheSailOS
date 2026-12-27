using System.Globalization;
using TheSailOS.Core.History;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Time;
using TheSailOS.Core.Users;

namespace TheSailOS.Core;

/// <summary>The services of an opened system volume, connected in the right order.</summary>
public sealed class SailSystem
{
    private static readonly SailPath s_mark = SailPath.Parse("/System/volume.db");
    private static readonly SailPath s_systemDirectory = SailPath.Parse("/System");
    private static readonly SailPath s_homeDirectory = SailPath.Parse("/Home");

    private SailSystem(DiskStore store, PasswordHasher hasher, TimeProvider clock, bool isLive)
    {
        IsLive = isLive;
        Store = store;
        store.Recover();
        store.CreateDirectory(s_systemDirectory);
        store.CreateDirectory(s_homeDirectory);
        store.CreateDirectory(VolumeTable.Directory);
        if (!store.FileExists(s_mark))
        {
            new RecordFile(store, s_mark, "volume 1").Save([]);
        }

        Settings = new SystemSettings(store);
        Clock = new SystemClock(clock, Settings);
        Log = new EventLog(store, Settings, Clock);
        Permissions = new PermissionCatalog(store);
        History = new FileHistory(store, Settings, Clock);
        Settings.Changing += (user, name, oldValue) =>
        {
            if (!TimeMachine.SettingsWithoutHistory.Contains(name))
            {
                History.NoteSetting(user, name, oldValue.ToString(CultureInfo.InvariantCulture));
            }
        };
        Files = new FileService(store, Permissions, History);
        Transfers = new FileTransfers(store, Files);
        TimeMachine = new TimeMachine(store, Permissions, Files, History, Settings);
        PasswordPolicy = new PasswordPolicy(Settings);
        Users = new UserDirectory(store, Permissions, hasher, PasswordPolicy, Clock, History);
        Authenticator = new Authenticator(Users, hasher, Settings, Log, Clock);

        int imported = LegacyImport.Run(store, Users, Permissions);
        if (imported > 0)
        {
            Log.Write(EventLevel.Info, Identity.SystemName, $"Imported {imported} accounts from TheSailOS 0.0.4");
        }
    }

    /// <summary>The volume is in memory: everything is lost at shutdown.</summary>
    public bool IsLive { get; }

    public DiskStore Store { get; }

    public SystemClock Clock { get; }

    public SystemSettings Settings { get; }

    public EventLog Log { get; }

    public PermissionCatalog Permissions { get; }

    public FileService Files { get; }

    /// <summary>Copies of any size.</summary>
    public FileTransfers Transfers { get; }

    public FileHistory History { get; }

    public TimeMachine TimeMachine { get; }

    public PasswordPolicy PasswordPolicy { get; }

    public UserDirectory Users { get; }

    public Authenticator Authenticator { get; }

    /// <summary>Nobody can log in yet: the first administrator has to be created.</summary>
    public bool NeedsSetup => Users.Accounts.Count == 0;

    /// <summary>Whether a mounted volume belongs to TheSailOS. Only looks, so it is safe for any disk.</summary>
    public static bool IsSystemVolume(string rootDirectory)
    {
        var store = new DiskStore(rootDirectory);
        return store.FileExists(s_mark) || LegacyImport.IsLegacyVolume(store);
    }

    /// <param name="rootDirectory">Where the volume is mounted.</param>
    /// <param name="clock">The hardware clock.</param>
    /// <param name="hasher">The password hashing, cheaper in tests.</param>
    /// <param name="isLive">Whether the volume is in memory.</param>
    /// <exception cref="InvalidDataException">A database of the system is damaged.</exception>
    public static SailSystem Open(string rootDirectory, TimeProvider clock, PasswordHasher? hasher = null, bool isLive = false) =>
        new(new DiskStore(rootDirectory), hasher ?? new PasswordHasher(), clock, isLive);
}
