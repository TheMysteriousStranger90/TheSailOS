using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Lua;

/// <summary>What a script may reach. This one is for the scripts users have written or chosen themselves: they may do what their user may.</summary>
/// <param name="session">Whose rights it has.</param>
/// <param name="directory">Where its other files are, for <c>require</c>.</param>
public class LuaAccess(ShellSession session, SailPath directory)
{
    public ShellSession Session => session;

    protected SailPath Directory => directory;

    /// <summary>Where it may keep something without being asked, or <see langword="null"/> if there is no such place.</summary>
    public virtual SailPath? OwnFiles => null;

    /// <summary>Understands a path of the script and checks it.</summary>
    /// <exception cref="UnauthorizedAccessException">It may not go there.</exception>
    public virtual SailPath Resolve(string path, bool isWriting) => session.Resolve(path);

    /// <summary>A file of the script itself.</summary>
    public SailPath ResolveModule(string name) => SailPath.Parse(name.Replace('.', '/') + ".lua", directory);

    /// <returns>Whether the server may be in the local network.</returns>
    /// <exception cref="UnauthorizedAccessException">It may not talk to this server.</exception>
    public virtual bool RequireNetwork(string server) => true;

    /// <summary>Makes a command line of what a script wants to run.</summary>
    /// <exception cref="UnauthorizedAccessException">It may not run that.</exception>
    public virtual string GetCommandLine(IReadOnlyList<string> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return words.Count == 1 ? words[0] : Quote(words);
    }

    /// <exception cref="UnauthorizedAccessException">It may not tell the user anything.</exception>
    public virtual void RequireNotifications()
    {
    }

    /// <exception cref="UnauthorizedAccessException">It may not make a sound.</exception>
    public virtual void RequireSound()
    {
    }

    /// <summary>Words that the shell takes as they are.</summary>
    protected static string Quote(IReadOnlyList<string> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return string.Join(' ', words.Select(static word => "'" + word.Replace("'", "'\"'\"'", StringComparison.Ordinal) + "'"));
    }
}
