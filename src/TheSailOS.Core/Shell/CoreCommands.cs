using TheSailOS.Core.Shell.Commands;
using TheSailOS.Core.Shell.Commands.Files;
using TheSailOS.Core.Shell.Commands.Scripting;
using TheSailOS.Core.Shell.Commands.Text;
using TheSailOS.Core.Shell.Commands.Users;

namespace TheSailOS.Core.Shell;

/// <summary>The commands that need no hardware. This is the only place where they are registered.</summary>
public static class CoreCommands
{
    /// <returns>The interpreter for these commands and those registered later.</returns>
    public static CommandInterpreter Register(CommandRegistry registry, SailSystem system, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(system);

        var interpreter = new CommandInterpreter(registry, system.Files);

        registry.Register(new HelpCommand(registry));
        registry.Register(new AboutCommand());
        registry.Register(new EchoCommand());
        registry.Register(ClockCommand.Date(clock));
        registry.Register(ClockCommand.Time(clock));
        registry.Register(new LogCommand(system.Log));
        registry.Register(new SettingsCommand(system));

        registry.Register(new ListCommand(system.Files));
        registry.Register(new ChangeDirectoryCommand(system.Files));
        registry.Register(new PrintDirectoryCommand());
        registry.Register(new ReadCommand(system.Files));
        registry.Register(new WriteCommand(system.Files));
        registry.Register(new MakeDirectoryCommand(system.Files));
        registry.Register(new CopyCommand(system.Files));
        registry.Register(new MoveCommand(system.Files));
        registry.Register(new DeleteCommand(system.Files));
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

        registry.Register(new SearchCommand(system.Files));
        registry.Register(new SortCommand(system.Files));
        registry.Register(new UniqueCommand(system.Files));
        registry.Register(new WordCountCommand(system.Files));
        registry.Register(new HeadCommand(system.Files));
        registry.Register(new TailCommand(system.Files));
        registry.Register(new CutCommand(system.Files));
        registry.Register(new TeeCommand(system.Files));
        registry.Register(new TranslateCommand());
        registry.Register(new SequenceCommand());

        registry.Register(new RunCommand(interpreter));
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
        registry.Register(new WhichCommand(registry, system.Files));
        registry.Register(new HistoryCommand(system.Files));
        registry.Register(new SleepCommand());
        registry.Register(new ListJobsCommand());
        registry.Register(new WaitCommand());
        registry.Register(new StopJobCommand());

        registry.Register(new WhoAmICommand());
        registry.Register(new UserInfoCommand(system.Users));
        registry.Register(new LogoutCommand(system.Log));
        registry.Register(new ChangePasswordCommand(system));
        registry.Register(new ChangeUserNameCommand(system));
        registry.Register(new ListUsersCommand(system.Users, clock));
        registry.Register(new CreateUserCommand(system));
        registry.Register(new DeleteUserCommand(system));
        registry.Register(new UserAdminCommand(system));
        return interpreter;
    }
}
