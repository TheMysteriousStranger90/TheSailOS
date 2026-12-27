using TheSailOS.Core.Shell.Commands;
using TheSailOS.Core.Shell.Commands.Applications;
using TheSailOS.Core.Shell.Commands.Files;
using TheSailOS.Core.Shell.Commands.Games;
using TheSailOS.Core.Shell.Commands.Input;
using TheSailOS.Core.Shell.Commands.Lua;
using TheSailOS.Core.Shell.Commands.Network;
using TheSailOS.Core.Shell.Commands.Planning;
using TheSailOS.Core.Shell.Commands.Scripting;
using TheSailOS.Core.Shell.Commands.Sound;
using TheSailOS.Core.Shell.Commands.System;
using TheSailOS.Core.Shell.Commands.Text;
using TheSailOS.Core.Shell.Commands.TimeTravel;
using TheSailOS.Core.Shell.Commands.Users;

namespace TheSailOS.Core.Shell;

/// <summary>The commands that need no hardware. This is the only place where they are registered.</summary>
public static class CoreCommands
{
    internal static void Register(SystemRuntime runtime)
    {
        CommandRegistry registry = runtime.Commands;
        CommandInterpreter interpreter = runtime.Interpreter;
        SailSystem system = runtime.System;
        TimeProvider clock = runtime.Clock;

        registry.Register(new HelpCommand(registry));
        registry.Register(new AboutCommand());
        registry.Register(new LicensesCommand());
        registry.Register(new EchoCommand());
        registry.Register(new ClearCommand());
        registry.Register(ClockCommand.Date(clock));
        registry.Register(ClockCommand.Time(clock));
        registry.Register(new SetTimeCommand(system, runtime.Time));
        registry.Register(new DownloadCommand(runtime.Downloads));
        registry.Register(new RemoteCommand(runtime));
        registry.Register(new DownloadsCommand(runtime.Downloads));
        registry.Register(new LogCommand(system.Log));
        registry.Register(new SettingsCommand(system));

        registry.Register(new ListCommand(system.Files));
        registry.Register(new ChangeDirectoryCommand(system.Files));
        registry.Register(new PrintDirectoryCommand());
        registry.Register(new ReadCommand(system.Files));
        registry.Register(new WriteCommand(system.Files));
        registry.Register(new MakeDirectoryCommand(system.Files));
        registry.Register(new CopyCommand(system.Files, system.Transfers));
        registry.Register(new MoveCommand(system.Files, system.Transfers));
        registry.Register(new DeleteCommand(system.Files));
        registry.Register(new TrashCommand(runtime.Trash));
        registry.Register(new UnzipCommand(system.Files, system.Transfers));
        registry.Register(new MountCommand(runtime.Volumes));
        registry.Register(new EjectCommand(runtime.Volumes));
        registry.Register(new FormatStickCommand(runtime.Volumes));
        registry.Register(new DevicesCommand(runtime.Probe));
        registry.Register(new ShowPermissionsCommand(system.Files));
        registry.Register(new SetPermissionsCommand(system));
        registry.Register(new BackCommand(system.Files));
        registry.Register(new CreateFileCommand(system.Files));
        registry.Register(new RenameCommand(system.Files));
        registry.Register(new FindCommand(system.Files));
        registry.Register(new TreeCommand(system.Files));
        registry.Register(new ChecksumCommand(system.Files));
        registry.Register(new CompareCommand(system.Files));
        registry.Register(new ChangeModeCommand(system));
        registry.Register(new ChangeOwnerCommand(system));

        registry.Register(new UndoCommand(system));
        registry.Register(new RedoCommand(system.TimeMachine));
        registry.Register(new VersionsCommand(system));
        registry.Register(new RestoreCommand(system));
        registry.Register(new SnapshotCommand(system));

        registry.Register(new SearchCommand(system.Files));
        registry.Register(new SortCommand(system.Files));
        registry.Register(new UniqueCommand(system.Files));
        registry.Register(new WordCountCommand(system.Files));
        registry.Register(new HeadCommand(system.Files));
        registry.Register(new TailCommand(system.Files));
        registry.Register(new CutCommand(system.Files));
        registry.Register(new TeeCommand(system.Files));
        registry.Register(new MoreCommand(system.Files));
        registry.Register(new TranslateCommand());
        registry.Register(new SequenceCommand());

        registry.Register(new RunCommand(interpreter));
        registry.Register(new LuaCommand(runtime));
        registry.Register(new PackageCommand(runtime));
        registry.Register(new SourceCommand(interpreter));
        registry.Register(new ExitCommand());
        registry.Register(LoopCommand.Break);
        registry.Register(LoopCommand.Continue);
        registry.Register(new TestCommand(system.Files));
        registry.Register(new ResultCommand(true));
        registry.Register(new ResultCommand(false));
        registry.Register(new SetVariableCommand());
        registry.Register(new UnsetVariableCommand());
        registry.Register(new AskCommand());
        registry.Register(new AliasCommand(system.Files));
        registry.Register(new RemoveAliasCommand(system.Files));
        registry.Register(new WhichCommand(registry, system.Files, runtime.Packages));
        registry.Register(new HistoryCommand(system.Files));
        registry.Register(new SleepCommand());
        registry.Register(new ListJobsCommand());
        registry.Register(new WaitCommand());
        registry.Register(new StopJobCommand());

        registry.Register(new WhoAmICommand());
        registry.Register(new UserInfoCommand(system.Users));
        registry.Register(new LogoutCommand(system.Log));
        registry.Register(new ChangePasswordCommand(system));
        registry.Register(new ChangeUserNameCommand(system, runtime.Tasks));
        registry.Register(new ListUsersCommand(system.Users, clock));
        registry.Register(new CreateUserCommand(runtime.Accounts));
        registry.Register(new DeleteUserCommand(system, runtime.Accounts));
        registry.Register(new UserAdminCommand(system, runtime.Accounts));

        registry.Register(new ProcessCommand(runtime.Processes, clock));
        registry.Register(new ServiceCommand(runtime.Services, system.Log));
        registry.Register(new SessionCommand(runtime.Sessions, system.Log, clock));
        registry.Register(new ProcessorCommand(runtime.Processes.Probe));
        registry.Register(new UptimeCommand(runtime.Processes.Probe));
        registry.Register(new ScheduleCommand(runtime));
        registry.Register(new TimerCommand(runtime.Timers));
        registry.Register(new AlarmCommand(runtime.Alarms));
        registry.Register(new CalendarCommand(runtime.Calendar, clock));
        registry.Register(new DisksCommand(runtime));
        registry.Register(new SetupDiskCommand(runtime));
        registry.Register(new UpdateSystemCommand(runtime));
        registry.Register(new FreeSpaceCommand(runtime));

        registry.Register(new NetworkConfigureCommand(runtime));
        registry.Register(new NetworkShutdownCommand(runtime));
        registry.Register(new NetworkStatusCommand(runtime));
        registry.Register(new PingCommand(runtime.NetworkControl));
        registry.Register(new ResolveCommand());
        registry.Register(new TcpClientCommand());
        registry.Register(new TcpServerCommand());
        registry.Register(new UdpClientCommand());
        registry.Register(new UdpServerCommand());

        registry.Register(new PlayAudioCommand(system.Files, runtime.Sound));
        registry.Register(new StopAudioCommand(runtime.Sound));
        registry.Register(new VolumeCommand(runtime.Sound));
        registry.Register(new BeepCommand(runtime.Sound, system.Files));

        registry.Register(new KeyboardCommand(runtime.Keyboard));

        registry.Register(new CalculatorCommand());
        registry.Register(new TextEditorCommand(system.Files));
        registry.Register(new SnakeCommand(runtime.Scores));
        registry.Register(new TetrisCommand(runtime.Scores));
        registry.Register(new TicTacToeCommand());
    }
}
