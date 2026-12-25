namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class WhoAmICommand : IShellCommand
{
    public string Name => "whoami";

    public string Summary => "Shows your name and groups";

    public string Usage => "whoami";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Output.WriteLine($"{context.Session.UserName} ({string.Join(", ", context.Session.Identity.Groups)})");
        return ExitCode.Success;
    }
}
