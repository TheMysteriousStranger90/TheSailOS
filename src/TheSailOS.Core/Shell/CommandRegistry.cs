using System.Diagnostics.CodeAnalysis;

namespace TheSailOS.Core.Shell;

/// <summary>The commands the shell knows. Names are not case-sensitive.</summary>
public sealed class CommandRegistry
{
    private readonly SortedDictionary<string, IShellCommand> _commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly SortedDictionary<string, IShellCommand> _names = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>All commands, sorted by name.</summary>
    public IReadOnlyCollection<IShellCommand> Commands => _commands.Values;

    public void Register(IShellCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        foreach (string name in (IEnumerable<string>)[command.Name, .. command.OtherNames])
        {
            if (name.Length == 0 || name.Any(char.IsWhiteSpace))
            {
                throw new ArgumentException($"'{name}' is not a valid command name.", nameof(command));
            }

            if (!_names.TryAdd(name, command))
            {
                throw new ArgumentException($"The command '{name}' is already registered.", nameof(command));
            }
        }

        _commands.Add(command.Name, command);
    }

    /// <summary>All names, including the other names of commands, sorted.</summary>
    public IReadOnlyCollection<string> Names => _names.Keys;

    public bool TryGet(string name, [NotNullWhen(true)] out IShellCommand? command) =>
        _names.TryGetValue(name, out command);

    /// <summary>Finds the command a mistyped name most likely stands for, or <see langword="null"/>.</summary>
    public string? FindSimilar(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        int bestDistance = name.Length <= 3 ? 1 : 2;
        string? best = null;

        foreach (string candidate in _names.Keys)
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

    /// <summary>How many letters are wrong, missing, extra or swapped with the next one, ignoring case.</summary>
    private static int EditDistance(string left, string right)
    {
        int[,] distances = new int[left.Length + 1, right.Length + 1];
        for (int i = 0; i <= left.Length; i++)
        {
            distances[i, 0] = i;
        }

        for (int j = 0; j <= right.Length; j++)
        {
            distances[0, j] = j;
        }

        bool AreSame(int i, int j) => char.ToUpperInvariant(left[i]) == char.ToUpperInvariant(right[j]);

        for (int i = 1; i <= left.Length; i++)
        {
            for (int j = 1; j <= right.Length; j++)
            {
                int distance = Math.Min(
                    distances[i - 1, j - 1] + (AreSame(i - 1, j - 1) ? 0 : 1),
                    Math.Min(distances[i - 1, j], distances[i, j - 1]) + 1);
                if (i > 1 && j > 1 && AreSame(i - 1, j - 2) && AreSame(i - 2, j - 1))
                {
                    distance = Math.Min(distance, distances[i - 2, j - 2] + 1);
                }

                distances[i, j] = distance;
            }
        }

        return distances[left.Length, right.Length];
    }
}
