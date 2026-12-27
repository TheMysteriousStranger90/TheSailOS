using System.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Editing;

/// <summary>
/// Completes commands and aliases at the start of a command, variables after <c>$</c>, and files everywhere else.
/// It shows only what the user may see.
/// </summary>
public sealed class CommandCompleter(CommandRegistry registry, FileService files)
{
    private const string SpecialCharacters = " \t'\"\\$|&;<>()*?#";
    private static readonly string[] s_directoryCommands = ["cd", "tree", "rmdir"];
    private static readonly string[] s_commandNameCommands = ["help", "man", "which"];
    private static readonly string[] s_keywords = ["if", "then", "elif", "else", "while", "do", "!"];
    private static readonly string[] s_variables = ["HOME", "USER", "PWD"];

    public Completion? Complete(string line, int cursor, ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(session);

        (int start, string word, char quote, string? command) = FindWord(line[..cursor]);
        int dollar = word.LastIndexOf('$');
        if (dollar >= 0 && quote != '\'' && word[(dollar + 1)..].All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
        {
            int nameStart = cursor - (word.Length - dollar - 1);
            return new Completion(nameStart, CompleteNames(word[(dollar + 1)..], [.. s_variables, .. session.Variables.Keys], isCaseSensitive: true));
        }

        bool isCommandName = command is null || s_commandNameCommands.Contains(command, StringComparer.OrdinalIgnoreCase);
        if (isCommandName && !word.Contains('/', StringComparison.Ordinal) && quote == '\0')
        {
            bool isAdministrator = session.Identity.IsAdministrator;
            IEnumerable<string> names = registry.Commands
                .Where(candidate => !candidate.RequiresAdministrator || isAdministrator)
                .SelectMany(candidate => (IEnumerable<string>)[candidate.Name, .. candidate.OtherNames])
                .Concat(session.Aliases.Keys)
                .Distinct(StringComparer.OrdinalIgnoreCase);
            return new Completion(start, CompleteNames(word, names, isCaseSensitive: false));
        }

        bool isDirectoryWanted = command is not null && s_directoryCommands.Contains(command, StringComparer.OrdinalIgnoreCase);
        return new Completion(start, CompletePath(word, quote, isDirectoryWanted, session));
    }

    /// <summary>
    /// Finds the word before the cursor and the command it belongs to. The line does not have to be complete,
    /// so this does not use the parser.
    /// </summary>
    private static (int Start, string Word, char Quote, string? Command) FindWord(string text)
    {
        int start = 0;
        var word = new StringBuilder();
        bool hasWord = false;
        char quote = '\0';
        string? command = null;
        bool isRedirection = false;

        void Finish()
        {
            if (hasWord && !isRedirection && command is null)
            {
                string value = word.ToString();
                bool isAssignment = value.IndexOf('=', StringComparison.Ordinal) > 0;
                command = isAssignment || s_keywords.Contains(value) ? null : value;
            }

            isRedirection &= !hasWord;
            word.Clear();
            hasWord = false;
        }

        for (int i = 0; i < text.Length; i++)
        {
            char character = text[i];
            if (!hasWord)
            {
                start = i;
            }

            if (character == '\\' && quote != '\'' && i + 1 < text.Length)
            {
                word.Append(text[++i]);
                hasWord = true;
            }
            else if (quote != '\0')
            {
                if (character == quote)
                {
                    quote = '\0';
                }
                else
                {
                    word.Append(character);
                }
            }
            else if (character is '\'' or '"')
            {
                quote = character;
                hasWord = true;
            }
            else if (char.IsWhiteSpace(character))
            {
                Finish();
            }
            else if (character is '|' or '&' or ';' or '(')
            {
                Finish();
                command = null;
                isRedirection = false;
            }
            else if (character is '<' or '>')
            {
                Finish();
                isRedirection = true;
            }
            else
            {
                word.Append(character);
                hasWord = true;
            }
        }

        // After ">" a file is wanted, even if no command was typed yet.
        return (hasWord ? start : text.Length, word.ToString(), quote, isRedirection ? command ?? ">" : command);
    }

    private static CompletionCandidate[] CompleteNames(string start, IEnumerable<string> names, bool isCaseSensitive)
    {
        StringComparison comparison = isCaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return
        [
            .. names.Where(name => name.StartsWith(start, comparison))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(name => new CompletionCandidate(name, name, IsFinal: true)),
        ];
    }

    private CompletionCandidate[] CompletePath(string typed, char quote, bool isDirectoryWanted, ShellSession session)
    {
        int slash = typed.LastIndexOf('/');
        string directory = typed[..(slash + 1)];
        string start = typed[(slash + 1)..];

        IReadOnlyList<FileEntry> entries;
        try
        {
            entries = files.List(session.Identity, session.Resolve(directory.Length == 0 ? "." : directory));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [];
        }

        return
        [
            .. entries
                .Where(entry => entry.Name.StartsWith(start, StringComparison.OrdinalIgnoreCase)
                    && (entry.IsDirectory || !isDirectoryWanted)
                    && (!entry.IsHidden || start.StartsWith('.')))
                .Select(entry =>
                {
                    string name = entry.Name + (entry.IsDirectory ? "/" : "");
                    return new CompletionCandidate(Quote(directory + name, quote, !entry.IsDirectory), name, !entry.IsDirectory);
                }),
        ];
    }

    private static string Quote(string path, char quote, bool isFinal)
    {
        if (quote != '\0')
        {
            return quote + path + (isFinal ? quote : "");
        }

        var result = new StringBuilder();
        foreach (char character in path)
        {
            if (SpecialCharacters.Contains(character, StringComparison.Ordinal))
            {
                result.Append('\\');
            }

            result.Append(character);
        }

        return result.ToString();
    }
}
