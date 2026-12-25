using TheSailOS.Core.Input;
using TheSailOS.Core.Network;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Scheduling;
using TheSailOS.Core.Services;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Sound;

namespace TheSailOS.Core;

/// <summary>Everything that runs on top of an opened volume: processes, sessions, services, sound, network and keyboard.</summary>
public sealed class SystemRuntime
{
    private readonly SchedulerService _scheduler;

    /// <param name="system">The opened volume.</param>
    /// <param name="clock">The time.</param>
    /// <param name="probe">Threads and processors.</param>
    /// <param name="network">The network card.</param>
    /// <param name="sound">The sound card.</param>
    /// <param name="keyboard">The keyboard.</param>
    public SystemRuntime(
        SailSystem system, TimeProvider clock, ISystemProbe probe, INetworkControl network, ISoundOutput sound, IKeyboardControl keyboard)
    {
        ArgumentNullException.ThrowIfNull(system);

        System = system;
        Clock = clock;
        NetworkControl = network;
        Processes = new ProcessTable(probe, clock);
        Sessions = new SessionTable(clock);
        Tasks = new TaskTable(system.Store, clock);
        Timers = new TimerTable(clock);
        Sound = new SoundPlayer(sound, system.Settings);
        Network = new NetworkService(network, system.Store, system.Log);
        Memory = new MemoryService(probe, () => Sound.IsPlaying, GC.Collect);
        Keyboard = new KeyboardService(keyboard, system.Settings);
        Commands = new CommandRegistry();
        Interpreter = new CommandInterpreter(Commands, system.Files, Processes);
        _scheduler = new SchedulerService(system, Processes, Sessions, Tasks, Timers, Sound, Interpreter);

        Services = new ServiceManager(system.Store, Processes, system.Log);
        Services.Register(_scheduler);
        Services.Register(Network);
        Services.Register(Keyboard);
        Services.Register(Memory);
        CoreCommands.Register(this);
    }

    public SailSystem System { get; }

    public TimeProvider Clock { get; }

    public INetworkControl NetworkControl { get; }

    public ProcessTable Processes { get; }

    public SessionTable Sessions { get; }

    public TaskTable Tasks { get; }

    public TimerTable Timers { get; }

    public SoundPlayer Sound { get; }

    public NetworkService Network { get; }

    public KeyboardService Keyboard { get; }

    public MemoryService Memory { get; }

    public ServiceManager Services { get; }

    public CommandRegistry Commands { get; }

    public CommandInterpreter Interpreter { get; }

    /// <summary>Runs a task now, in addition to its schedule.</summary>
    public void StartTask(ScheduledTask task) => _scheduler.StartTask(task);
}
