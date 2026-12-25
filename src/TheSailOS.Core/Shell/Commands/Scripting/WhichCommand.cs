using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class WhichCommand(CommandRegistry registry, FileService files) : IShellCommand
{
    public string Name => "which";

    public string Summary => "Tells what a name stands for: an alias, a command or a script";

    public string Usage => "which <name>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        string? description = context.Session.Aliases.TryGetValue(name, out string? text) ? $"alias for '{text}'"
            : registry.TryGet(name, out IShellCommand? command) ? (command.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ? "command" : $"other name of {command.Name}")
            : UserShellFiles.Exists(files, context.Session, name) ? $"file {context.Session.Resolve(name)}"
            : null;
        if (description is null)
        {
            context.Error.WriteLine($"{Name}: '{name}' is unknown");
            return ExitCode.Failure;
        }

        context.Output.WriteLine($"{name}: {description}");
        return ExitCode.Success;
    }
}
