namespace TheSailOS.Core.Shell;

/// <summary>The sessions on all consoles.</summary>
public sealed class SessionTable(TimeProvider clock)
{
    private readonly Lock _lock = new();
    private readonly SortedDictionary<int, SessionEntry> _entries = [];
    private int _lastId;

    public IReadOnlyList<SessionEntry> Entries
    {
        get
        {
            lock (_lock)
            {
                return [.. _entries.Values];
            }
        }
    }

    public SessionEntry Add(ShellSession session, int console)
    {
        lock (_lock)
        {
            var entry = new SessionEntry(++_lastId, session, console, clock.GetUtcNow());
            _entries.Add(entry.Id, entry);
            return entry;
        }
    }

    public void Remove(SessionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        lock (_lock)
        {
            _entries.Remove(entry.Id);
        }
    }

    public void CountCommand(SessionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        entry.LastActivity = clock.GetUtcNow();
        entry.CommandCount++;
    }

    /// <summary>Shows a message in every session of a user, also while a command line is being typed.</summary>
    public void Notify(string userName, string message)
    {
        foreach (SessionEntry entry in Entries)
        {
            if (entry.Session.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase))
            {
                entry.Session.Messages.Enqueue(message);
            }
        }
    }
}
