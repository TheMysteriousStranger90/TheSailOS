namespace TheSailOS.Core.Shell;

/// <summary>A shell command. It describes itself, so registering it once is enough for help and suggestions.</summary>
public interface IShellCommand
{
    string Name { get; }

    /// <summary>Other names, for example the one Unix uses.</summary>
    IReadOnlyList<string> OtherNames => [];

    /// <summary>One line for the command list.</summary>
    string Summary { get; }

    /// <summary>Call syntax, for example <c>echo [text...]</c>.</summary>
    string Usage { get; }

    /// <summary>The interpreter does not even start such a command for anyone else.</summary>
    bool RequiresAdministrator => false;

    /// <summary>Everybody at the machine may do it, but from somewhere else only an administrator, see <see cref="ShellSession.IsAway"/>.</summary>
    bool RequiresPresence => false;

    /// <summary>Draws on the screen or reads keys itself, so it cannot run in a pipe or in the background.</summary>
    bool RequiresScreen => false;

    /// <summary>Asks for passwords. A line that gave it arguments it does not take is kept out of the history.</summary>
    bool AsksForPassword => false;

    /// <returns>One of the <see cref="ExitCode"/> values, or a code of the command's own.</returns>
    int Execute(CommandContext context);
}
