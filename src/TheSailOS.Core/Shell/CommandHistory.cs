namespace TheSailOS.Core.Shell;

/// <summary>The commands of a session, oldest first.</summary>
public sealed class CommandHistory
{
    public const int MaximumEntries = 500;

    private readonly List<string> _entries = [];

    public IReadOnlyList<string> Entries => _entries;

    /// <returns>Whether the command was added; the same command twice in a row counts once.</returns>
    public bool Add(string command)
    {
        if (string.IsNullOrWhiteSpace(command) || (_entries.Count > 0 && _entries[^1] == command))
        {
            return false;
        }

        if (_entries.Count == MaximumEntries)
        {
            _entries.RemoveAt(0);
        }

        _entries.Add(command);
        return true;
    }

    public void Clear() => _entries.Clear();
}
