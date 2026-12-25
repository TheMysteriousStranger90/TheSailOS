using System.Text;
using TheSailOS.Core.Shell.Syntax;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell;

/// <summary>
/// What the shell keeps in the home directory of its user: aliases, history and the script that runs at login.
/// It is read and written with the rights of that user.
/// </summary>
internal static class UserShellFiles
{
    public const string Profile = "~/.profile";
    private const string Aliases = "~/.aliases";
    private const string History = "~/.history";

    public static bool Exists(FileService files, ShellSession session, string name)
    {
        try
        {
            return !files.GetEntry(session.Identity, session.Resolve(name)).IsDirectory;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void Load(FileService files, ShellSession session)
    {
        foreach (string line in ReadLines(files, session, Aliases))
        {
            int separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0 && IsAliasName(line[..separator]))
            {
                session.Aliases[line[..separator]] = line[(separator + 1)..];
            }
        }

        string[] commands = ReadLines(files, session, History);
        foreach (string command in commands.TakeLast(CommandHistory.MaximumEntries))
        {
            session.History.Add(command);
        }

        // New commands are only appended, so the file is cut from time to time.
        if (commands.Length > 2 * CommandHistory.MaximumEntries)
        {
            SaveHistory(files, session);
        }
    }

    public static bool IsAliasName(string name) =>
        name.Length > 0 && name.All(character => char.IsLetterOrDigit(character) || character is '-' or '_' or '.');

    /// <exception cref="ShellSyntaxException">The text is not a command.</exception>
    public static void SetAlias(FileService files, ShellSession session, string name, string text)
    {
        if (!IsAliasName(name))
        {
            throw new ArgumentException($"'{name}' cannot be the name of an alias.");
        }

        if (text.Contains('\n', StringComparison.Ordinal) || ShellParser.Parse(text).Items.Count == 0)
        {
            throw new ArgumentException("An alias stands for one line with a command.");
        }

        session.Aliases[name] = text;
        SaveAliases(files, session);
    }

    public static void RemoveAlias(FileService files, ShellSession session, string name)
    {
        if (!session.Aliases.Remove(name))
        {
            throw new ArgumentException($"There is no alias '{name}'.");
        }

        SaveAliases(files, session);
    }

    public static void AppendHistory(FileService files, ShellSession session, string command) =>
        files.Append(session.Identity, session.Resolve(History), Encoding.UTF8.GetBytes(command + "\n"));

    public static void SaveHistory(FileService files, ShellSession session) =>
        Save(files, session, History, session.History.Entries);

    private static void SaveAliases(FileService files, ShellSession session) =>
        Save(files, session, Aliases, session.Aliases.OrderBy(alias => alias.Key, StringComparer.OrdinalIgnoreCase).Select(alias => $"{alias.Key}={alias.Value}"));

    private static void Save(FileService files, ShellSession session, string name, IEnumerable<string> lines) =>
        files.WriteAllBytes(session.Identity, session.Resolve(name), Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n"))));

    private static string[] ReadLines(FileService files, ShellSession session, string name) =>
        Exists(files, session, name)
            ? Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, session.Resolve(name))).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            : [];
}
