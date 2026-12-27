using System.Text;
using TheSailOS.Core.Shell.Execution;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.History;

/// <summary>
/// Which files have no history: what the shell, the scheduler and the browser write all the time, and what the user has listed in <c>~/.timemachine</c>, a name or a pattern in each line.
/// </summary>
internal sealed class IgnoreRules(DiskStore store)
{
    public const string FileName = ".timemachine";
    private const int HomeDepth = 2;

    private static readonly string[] s_always = [".history", ".tasks", ".visits", ".downloads", ".cookies"];
    private static readonly SailPath s_system = SailPath.Parse("/System");
    private static readonly SailPath s_home = SailPath.Parse("/Home");

    /// <summary>The patterns of each home directory. They are read once and again after a change of the file.</summary>
    private readonly Dictionary<string, string[]> _patterns = new(StringComparer.OrdinalIgnoreCase);

    public bool IsIgnored(SailPath path)
    {
        // Passwords and permissions never have a history. And a stick may be somewhere else when its files are wanted back.
        if (path.IsWithin(s_system) || path.IsWithin(VolumeTable.Directory))
        {
            return true;
        }

        IReadOnlyList<string> segments = path.Segments;
        if (!path.IsWithin(s_home) || segments.Count <= HomeDepth)
        {
            return false;
        }

        // The list of the trash finds its files itself, whatever has come back.
        if (s_always.Contains(segments[HomeDepth], StringComparer.OrdinalIgnoreCase)
            || (segments is [_, _, _, TrashBin.Index] && IsTrash(path.Parent)))
        {
            return true;
        }

        string[] patterns = GetPatterns(segments[1]);
        return patterns.Length > 0 && segments.Skip(HomeDepth).Any(name => patterns.Any(pattern => FileNamePattern.IsMatch(name, pattern)));
    }

    /// <summary>Whether this is the trash of a user.</summary>
    public static bool IsTrash(SailPath path) =>
        path.IsWithin(s_home) && path.Segments is [_, _, var name] && name.Equals(TrashBin.DirectoryName, StringComparison.OrdinalIgnoreCase);

    /// <summary>A file was changed; if it was a list of patterns, it has to be read again.</summary>
    public void Forget(SailPath path)
    {
        if (path.Name.Equals(FileName, StringComparison.OrdinalIgnoreCase))
        {
            _patterns.Clear();
        }
    }

    private string[] GetPatterns(string user)
    {
        if (!_patterns.TryGetValue(user, out string[]? patterns))
        {
            SailPath file = s_home.Combine(user).Combine(FileName);
            patterns = store.FileExists(file)
                ? Encoding.UTF8.GetString(store.ReadAllBytes(file)).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [];
            _patterns.Add(user, patterns);
        }

        return patterns;
    }
}
