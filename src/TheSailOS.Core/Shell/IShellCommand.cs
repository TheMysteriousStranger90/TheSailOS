namespace TheSailOS.Core.Shell;

/// <summary>A shell command. It describes itself, so registering it once is enough for help and suggestions.</summary>
public interface IShellCommand
{
    string Name { get; }

    /// <summary>One line for the command list.</summary>
    string Summary { get; }

    /// <summary>Call syntax, for example <c>echo [text...]</c>.</summary>
    string Usage { get; }

    /// <summary>The interpreter does not even start such a command for anyone else.</summary>
    bool RequiresAdministrator => false;

    /// <returns>One of the <see cref="ExitCode"/> values, or a code of the command's own.</returns>
    int Execute(CommandContext context);
}
