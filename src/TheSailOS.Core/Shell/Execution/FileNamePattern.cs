using System.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Execution;

/// <summary>Finds the files for a word such as <c>~/Documents/*.txt</c>. <c>*</c> stands for any text, <c>?</c> for one character.</summary>
internal static class FileNamePattern
{
    /// <summary>Precedes a <c>*</c> or <c>?</c> that was quoted and stands for itself.</summary>
    public const char Escape = '\0';

    public static bool IsPattern(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == Escape)
            {
                i++;
            }
            else if (text[i] is '*' or '?')
            {
                return true;
            }
        }

        return false;
    }

    public static string Unescape(string text) => text.Replace(Escape.ToString(), "", StringComparison.Ordinal);

    /// <summary>Quotes the characters that have a meaning here.</summary>
    public static string Quote(string text)
    {
        if (text.AsSpan().IndexOfAny('*', '?') < 0)
        {
            return text;
        }

        var quoted = new StringBuilder();
        foreach (char character in text)
        {
            quoted.Append(character is '*' or '?' ? $"{Escape}{character}" : character.ToString());
        }

        return quoted.ToString();
    }

    /// <returns>The names in alphabetical order, written the way the pattern was; empty if nothing fits.</returns>
    public static IReadOnlyList<string> Expand(string pattern, FileService files, ShellSession session)
    {
        string[] segments = pattern.Split('/');
        List<string> found = [""];
        for (int i = 0; i < segments.Length && found.Count > 0; i++)
        {
            bool isLast = i == segments.Length - 1;
            string end = isLast ? "" : "/";
            found = IsPattern(segments[i])
                ? [.. found.SelectMany(prefix => Match(prefix, segments[i], !isLast, files, session)).Select(name => name + end)]
                : [.. found.Select(prefix => prefix + Unescape(segments[i]) + end)];
        }

        return found;
    }

    /// <summary>Compares without case, like the file system.</summary>
    public static bool IsMatch(string name, string pattern)
    {
        // Remembers the last star, so the time is at most name length times pattern length.
        int n = 0, p = 0, star = -1, retry = 0;
        while (n < name.Length)
        {
            bool isQuoted = p + 1 < pattern.Length && pattern[p] == Escape;
            if (!isQuoted && p < pattern.Length && pattern[p] == '*')
            {
                star = ++p;
                retry = n;
            }
            else if (p < pattern.Length
                && ((!isQuoted && pattern[p] == '?') || char.ToUpperInvariant(pattern[isQuoted ? p + 1 : p]) == char.ToUpperInvariant(name[n])))
            {
                p += isQuoted ? 2 : 1;
                n++;
            }
            else if (star >= 0)
            {
                p = star;
                n = ++retry;
            }
            else
            {
                return false;
            }
        }

        return pattern.AsSpan(p).IndexOfAnyExcept('*') < 0;
    }

    private static IEnumerable<string> Match(string prefix, string pattern, bool directoriesOnly, FileService files, ShellSession session)
    {
        IReadOnlyList<FileEntry> entries;
        try
        {
            entries = files.List(session.Identity, session.Resolve(prefix.Length == 0 ? "." : prefix));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [];
        }

        return entries
            .Where(entry => (entry.IsDirectory || !directoriesOnly)
                && (!entry.IsHidden || pattern.StartsWith('.'))
                && IsMatch(entry.Name, pattern))
            .Select(entry => prefix + entry.Name)
            .Order(StringComparer.OrdinalIgnoreCase);
    }
}
