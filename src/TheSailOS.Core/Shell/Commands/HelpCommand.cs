namespace TheSailOS.Core.Shell.Commands;

public sealed class HelpCommand(CommandRegistry registry) : IShellCommand
{
    public string Name => "help";

    public string Summary => "Lists the commands or explains one of them";

    public string Usage => "help [command]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Arguments switch
        {
            [] => ListCommands(context),
            [var name] => Explain(name, context),
            _ => ExitCode.InvalidUsage,
        };
    }

    private int ListCommands(CommandContext context)
    {
        int nameWidth = registry.Commands.Max(command => command.Name.Length);

        foreach (IShellCommand command in registry.Commands)
        {
            if (!command.RequiresAdministrator || context.Session.Identity.IsAdministrator)
            {
                context.Output.WriteLine($"  {command.Name.PadRight(nameWidth)}  {command.Summary}");
            }
        }

        return ExitCode.Success;
    }

    private int Explain(string name, CommandContext context)
    {
        if (!registry.TryGet(name, out IShellCommand? command))
        {
            context.Error.WriteLine($"help: there is no command '{name}'");
            return ExitCode.Failure;
        }

        context.Output.WriteLine(command.Summary);
        context.Output.WriteLine($"Usage: {command.Usage}");
        return ExitCode.Success;
    }
}
