using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class AliasCommand(FileService files) : IShellCommand
{
    public string Name => "alias";

    public string Summary => "Shows aliases or creates one; they are kept for the next login";

    public string Usage => "alias, or alias <name>='<command>', or alias <name> <command...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ShellSession session = context.Session;
        if (context.Arguments.Count == 0)
        {
            foreach ((string alias, string command) in session.Aliases.OrderBy(alias => alias.Key, StringComparer.OrdinalIgnoreCase))
            {
                context.Output.WriteLine($"{alias}={command}");
            }

            return ExitCode.Success;
        }

        string name = context.Arguments[0];
        string text = string.Join(' ', context.Arguments.Skip(1));
        int separator = name.IndexOf('=', StringComparison.Ordinal);
        if (separator > 0 && context.Arguments.Count == 1)
        {
            (name, text) = (name[..separator], name[(separator + 1)..]);
        }
        else if (text.Length == 0)
        {
            return ExitCode.InvalidUsage;
        }

        UserShellFiles.SetAlias(files, session, name, text);
        return ExitCode.Success;
    }
}
