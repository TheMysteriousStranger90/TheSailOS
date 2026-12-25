namespace TheSailOS.Core.Shell.Commands;

public sealed class HelpCommand(CommandRegistry registry) : IShellCommand
{
    /// <summary>The names must fit on the smallest console.</summary>
    private const int Width = 78;

    public string Name => "help";

    public IReadOnlyList<string> OtherNames => ["man"];

    public string Summary => "Lists the commands or explains one of them";

    public string Usage => "help [command], or help all";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Arguments switch
        {
            [] => ListNames(context),
            ["all"] => Describe(context),
            [var name] => Explain(name, context),
            _ => ExitCode.InvalidUsage,
        };
    }

    private IShellCommand[] GetCommands(CommandContext context) =>
        [.. registry.Commands.Where(command => !command.RequiresAdministrator || context.Session.Identity.IsAdministrator)];

    private int ListNames(CommandContext context)
    {
        IShellCommand[] commands = GetCommands(context);
        int nameWidth = commands.Max(command => command.Name.Length) + 2;
        foreach (IShellCommand[] row in commands.Chunk(Width / nameWidth))
        {
            context.Output.WriteLine(string.Concat(row.Select(command => command.Name.PadRight(nameWidth))).TrimEnd());
        }

        context.Output.WriteLine();
        context.Output.WriteLine("help <command>    explains one of them");
        context.Output.WriteLine("help all | more   describes all of them, page by page");
        context.Output.WriteLine("Tab completes a name, Up goes back to earlier commands, Ctrl+C stops a command.");
        return ExitCode.Success;
    }

    private int Describe(CommandContext context)
    {
        IShellCommand[] commands = GetCommands(context);
        int nameWidth = commands.Max(command => command.Name.Length);
        foreach (IShellCommand command in commands)
        {
            context.Output.WriteLine($"{command.Name.PadRight(nameWidth)}  {command.Summary}");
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
        if (command.OtherNames.Count > 0)
        {
            context.Output.WriteLine($"Also called: {string.Join(", ", command.OtherNames)}");
        }

        return ExitCode.Success;
    }
}
