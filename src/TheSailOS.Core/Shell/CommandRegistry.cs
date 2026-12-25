using System.Diagnostics.CodeAnalysis;

namespace TheSailOS.Core.Shell;

/// <summary>The commands the shell knows. Names are not case-sensitive.</summary>
public sealed class CommandRegistry
{
    private readonly SortedDictionary<string, IShellCommand> _commands = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>All commands, sorted by name.</summary>
    public IReadOnlyCollection<IShellCommand> Commands => _commands.Values;

    public void Register(IShellCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Name.Length == 0 || command.Name.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException($"'{command.Name}' is not a valid command name.", nameof(command));
        }

        if (!_commands.TryAdd(command.Name, command))
        {
            throw new ArgumentException($"The command '{command.Name}' is already registered.", nameof(command));
        }
    }

    public bool TryGet(string name, [NotNullWhen(true)] out IShellCommand? command) =>
        _commands.TryGetValue(name, out command);

    /// <summary>Finds the command a mistyped name most likely stands for, or <see langword="null"/>.</summary>
    public string? FindSimilar(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        int bestDistance = name.Length <= 3 ? 1 : 2;
        string? best = null;

        foreach (string candidate in _commands.Keys)
        {
            int distance = EditDistance(name, candidate);
            if (distance < bestDistance || (distance == bestDistance && best is null))
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>Levenshtein distance, ignoring case.</summary>
    private static int EditDistance(string left, string right)
    {
        int[] previous = new int[right.Length + 1];
        int[] current = new int[right.Length + 1];

        for (int j = 0; j <= right.Length; j++)
        {
            previous[j] = j;
        }

        for (int i = 1; i <= left.Length; i++)
        {
            current[0] = i;

            for (int j = 1; j <= right.Length; j++)
            {
                bool same = char.ToUpperInvariant(left[i - 1]) == char.ToUpperInvariant(right[j - 1]);
                int substitution = previous[j - 1] + (same ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j], current[j - 1]) + 1);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }
}
