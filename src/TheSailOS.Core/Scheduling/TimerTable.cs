namespace TheSailOS.Core.Scheduling;

public sealed class TimerTable(TimeProvider clock)
{
    private const int MaximumTimersPerUser = 20;

    private readonly Lock _lock = new();
    private readonly SortedDictionary<int, UserTimer> _timers = [];
    private int _lastId;

    /// <summary>A time that only goes forward, also when somebody sets the clock.</summary>
    public TimeSpan Now => clock.GetElapsedTime(0);

    public IReadOnlyList<UserTimer> GetTimers(string owner)
    {
        lock (_lock)
        {
            return [.. _timers.Values.Where(timer => IsOwner(timer, owner))];
        }
    }

    public UserTimer Add(string owner, TimeSpan time, string text)
    {
        lock (_lock)
        {
            if (_timers.Values.Count(timer => IsOwner(timer, owner)) >= MaximumTimersPerUser)
            {
                throw new ArgumentException($"You already have {MaximumTimersPerUser} timers.");
            }

            var added = new UserTimer(++_lastId, owner, Now + time, text);
            _timers.Add(added.Id, added);
            return added;
        }
    }

    /// <exception cref="ArgumentException">The user has no such timer.</exception>
    public void Remove(int id, string owner)
    {
        lock (_lock)
        {
            if (!_timers.TryGetValue(id, out UserTimer? timer) || !IsOwner(timer, owner))
            {
                throw new ArgumentException($"There is no timer {id}.");
            }

            _timers.Remove(id);
        }
    }

    internal IReadOnlyList<UserTimer> TakeDue()
    {
        TimeSpan now = Now;
        lock (_lock)
        {
            UserTimer[] due = [.. _timers.Values.Where(timer => timer.Due <= now)];
            foreach (UserTimer timer in due)
            {
                _timers.Remove(timer.Id);
            }

            return due;
        }
    }

    private static bool IsOwner(UserTimer timer, string owner) => timer.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase);
}
