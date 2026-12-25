using TheSailOS.Core.Shell.Commands;
using TheSailOS.Core.Shell.Commands.Files;
using TheSailOS.Core.Shell.Commands.Users;

namespace TheSailOS.Core.Shell;

/// <summary>The commands that need no hardware. This is the only place where they are registered.</summary>
public static class CoreCommands
{
    public static void Register(CommandRegistry registry, SailSystem system, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(system);

        registry.Register(new HelpCommand(registry));
        registry.Register(new AboutCommand());
        registry.Register(new EchoCommand());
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

        registry.Register(new WhoAmICommand());
        registry.Register(new LogoutCommand(system.Log));
        registry.Register(new ChangePasswordCommand(system));
        registry.Register(new ChangeUserNameCommand(system));
        registry.Register(new ListUsersCommand(system.Users, clock));
        registry.Register(new CreateUserCommand(system));
        registry.Register(new DeleteUserCommand(system));
        registry.Register(new UserAdminCommand(system));
    }
}
