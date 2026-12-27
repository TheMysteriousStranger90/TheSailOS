using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Input;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Network;
using TheSailOS.Core.Network.Remote;
using TheSailOS.Core.Network.Remote.Screen;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Scheduling;
using TheSailOS.Core.Security;
using TheSailOS.Core.Services;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Sound;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Time;
using TheSailOS.Core.Users;

namespace TheSailOS.Core;

/// <summary>Everything that runs on top of an opened volume: processes, sessions, services, sound, network and keyboard.</summary>
public sealed class SystemRuntime
{
    private (int Width, int Height)? _bootScreen;
    private readonly SchedulerService _scheduler;

    /// <param name="system">The opened volume.</param>
    /// <param name="probe">Threads and processors.</param>
    /// <param name="network">The network card.</param>
    /// <param name="sound">The sound card.</param>
    /// <param name="keyboard">The keyboard.</param>
    /// <param name="disks">The disks.</param>
    public SystemRuntime(
        SailSystem system, ISystemProbe probe, INetworkControl network, ISoundOutput sound, IKeyboardControl keyboard, IDiskControl disks)
    {
        ArgumentNullException.ThrowIfNull(system);

        System = system;
        Probe = probe;
        SystemClock clock = system.Clock;
        NetworkControl = network;
        Disks = disks;
        Space = new SpaceMeter(system.Store, disks);
        system.Transfers.GetFreeSpace = Space.GetFree;
        Processes = new ProcessTable(probe, clock);
        Sessions = new SessionTable(clock);
        Tasks = new TaskTable(system.Store, clock);
        Accounts = new AccountManager(system, Tasks);
        Trash = new TrashBin(system.Files, clock);
        Volumes = new VolumeManager(system, disks, Sessions);
        system.Settings.Changed += name =>
        {
            if (name.StartsWith(SystemClock.SettingPrefix, StringComparison.Ordinal))
            {
                Tasks.Replan();
            }
            else if (name.StartsWith("screen.", StringComparison.Ordinal))
            {
                FollowScreenSize();
            }
        };
        Timers = new TimerTable(clock);
        Sound = new SoundPlayer(sound, system.Settings, Processes);
        Network = new NetworkService(network, system.Store, system.Log);
        Time = new TimeService(clock, network, system.Log);
        Memory = new MemoryService(probe, () => Sound.IsPlaying, GC.Collect);
        Keyboard = new KeyboardService(keyboard, system.Settings);
        Commands = new CommandRegistry();
        Interpreter = new CommandInterpreter(Commands, system.Files, Processes);
        _scheduler = new SchedulerService(system, Processes, Sessions, Tasks, Timers, Sound, Interpreter);

        Alarms = new AlarmBook(system.Files);
        Calendar = new CalendarBook(system.Files);
        Scores = new HighScoreTable(system.Files, clock);
        Notes = new NoteBook(system.Files, Trash);
        Downloads = new DownloadManager(system, Space, Processes, Sessions);
        Bookmarks = new BookmarkList(system.Files);
        Visits = new VisitList(system.Files, clock);
        Cookies = new CookieList(system.Files);

        Packages = new PackageManager(system.Files, Commands);
        Interpreter.FindOther = (session, name) => Packages.Find(session, name) is { Manifest.Kind: PackageKind.Command } package ? new PackageRunner(this, package) : null;

        Certificate = new ServerCertificate(system.Store, clock);
        Remote = new RemoteAccess(system, Sessions, network);
        RemoteServers = [new TelnetServer(this), new FtpServer(this), new StatusServer(this), new DesktopServer(this)];

        Services = new ServiceManager(system.Store, Processes, system.Log);
        Services.Register(_scheduler);
        Services.Register(Network);
        Services.Register(Time);
        Services.Register(Keyboard);
        Services.Register(Memory);
        Services.Register(new VolumeService(Volumes));
        Services.Register(new HistoryService(system, Space));
        Services.Register(new ReminderService(system, Sessions, Alarms, Calendar, Sound));
        foreach (RemoteServer server in RemoteServers)
        {
            Services.Register(server);
        }

        CoreCommands.Register(this);
    }

    public SailSystem System { get; }

    public SystemClock Clock => System.Clock;

    /// <summary>What the kernel knows about processors, memory and hardware.</summary>
    public ISystemProbe Probe { get; }

    public INetworkControl NetworkControl { get; }

    public IDiskControl Disks { get; }

    /// <summary>How much room the system volume has left.</summary>
    public SpaceMeter Space { get; }

    public AccountManager Accounts { get; }

    public TrashBin Trash { get; }

    /// <summary>USB sticks and CDs.</summary>
    public VolumeManager Volumes { get; }

    public ProcessTable Processes { get; }

    public SessionTable Sessions { get; }

    public TaskTable Tasks { get; }

    public TimerTable Timers { get; }

    public AlarmBook Alarms { get; }

    public CalendarBook Calendar { get; }

    public HighScoreTable Scores { get; }

    public NoteBook Notes { get; }

    public DownloadManager Downloads { get; }

    public BookmarkList Bookmarks { get; }

    /// <summary>The pages the users have seen.</summary>
    public VisitList Visits { get; }

    /// <summary>What web sites want to be told again.</summary>
    public CookieList Cookies { get; }

    public SoundPlayer Sound { get; }

    public NetworkService Network { get; }

    public TimeService Time { get; }

    public KeyboardService Keyboard { get; }

    public MemoryService Memory { get; }

    public ServiceManager Services { get; }

    public CommandRegistry Commands { get; }

    /// <summary>Programs the users have added.</summary>
    public PackageManager Packages { get; }

    public CommandInterpreter Interpreter { get; }

    /// <summary>What this machine shows to browsers and FTP programs.</summary>
    public ServerCertificate Certificate { get; }

    /// <summary>Who gets in from other machines.</summary>
    public RemoteAccess Remote { get; }

    public IReadOnlyList<RemoteServer> RemoteServers { get; }

    /// <summary>What a browser on another machine sees of the desktop.</summary>
    public RemoteScreen Screen { get; } = new();

    public bool IsNetworkOn => Services.IsRunning(Network.Name);

    /// <summary>Connects the machine until the next start, or takes it from the network.</summary>
    public void SwitchNetwork(bool isOn)
    {
        if (isOn)
        {
            Services.Start(Network.Name);
        }
        else
        {
            Services.Stop(Network.Name);
            NetworkControl.Disable();
        }
    }

    /// <summary>Opens or closes a way in from other machines, now and for the next starts.</summary>
    public void SwitchServer(RemoteServer server, bool isOn)
    {
        ArgumentNullException.ThrowIfNull(server);

        Services.SetEnabled(server.Name, isOn);
        if (isOn == Services.IsRunning(server.Name))
        {
            return;
        }

        if (isOn)
        {
            Services.Start(server.Name);
        }
        else
        {
            Services.Stop(server.Name);
        }
    }

    /// <summary>
    /// The disks a system without one could use. Sticks are left out: the computer may have just started from one.
    /// </summary>
    public IReadOnlyList<DiskInfo> FindSetupDisks()
    {
        lock (System.Store.SyncRoot)
        {
            return [.. Disks.GetDisks().Where(disk => !disk.IsStick && Disks.FindProblem(disk.Name) is null)];
        }
    }

    /// <summary>Erases a disk for a new system. Whoever calls it has asked for the name of the disk again.</summary>
    /// <param name="administrator">Who has decided it.</param>
    /// <param name="name">The disk.</param>
    /// <param name="report">Told how much is done, in percent, on the thread of the caller.</param>
    /// <returns>Whether the computer can start from it.</returns>
    public bool SetUpDisk(string administrator, string name, Action<int>? report = null)
    {
        bool isBootable = Disks.SetUp(name, System.Store.SyncRoot, report ?? (static _ => { }));
        System.Log.Write(EventLevel.Warning, administrator, $"Disk {name} erased and set up{(isBootable ? ", the computer can start from it" : "")}");
        return isBootable;
    }

    /// <summary>Puts the system of the disc in the drive onto the disk. The next start uses it.</summary>
    /// <returns>False if it is there already.</returns>
    public bool UpdateSystem(string administrator, Action<int> report)
    {
        bool isNew = Disks.UpdateSystem(System.Store.SyncRoot, report);
        if (isNew)
        {
            System.Log.Write(EventLevel.Warning, administrator, "System on the disk updated from the disc");
        }

        return isNew;
    }

    /// <summary>The boot loader sets the size of the screen, so its menu has to follow the settings, also when they are taken back.</summary>
    private void FollowScreenSize()
    {
        (int width, int height) = (System.Settings["screen.width"], System.Settings["screen.height"]);
        if (!Disks.HasBootMenu || (width, height) == _bootScreen)
        {
            return;
        }

        _bootScreen = (width, height);
        try
        {
            lock (System.Store.SyncRoot)
            {
                Disks.SetBootScreen(width, height);
            }
        }
        catch (IOException exception)
        {
            System.Log.Write(EventLevel.Error, Identity.SystemName, $"The size of the screen was not saved for the next start: {exception.Message}");
        }
    }

    /// <summary>Runs a task now, in addition to its schedule.</summary>
    public void StartTask(ScheduledTask task) => _scheduler.StartTask(task);
}
