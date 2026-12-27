using System.Globalization;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell.Syntax;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Scheduling;

/// <summary>The scheduled tasks of all users, kept in <c>/System/tasks.db</c>.</summary>
public sealed class TaskTable
{
    private const int MaximumTasksPerUser = 50;

    private readonly Lock _lock = new();
    private readonly TimeProvider _clock;
    private readonly RecordFile _file;
    private readonly SortedDictionary<int, ScheduledTask> _tasks = [];

    public TaskTable(DiskStore store, TimeProvider clock)
    {
        _clock = clock;
        _file = new RecordFile(store, SailPath.Parse("/System/tasks.db"), "tasks 1");
        DateTimeOffset now = clock.GetLocalNow();
        foreach (string[] fields in _file.Load() ?? [])
        {
            if (fields is not [var number, var owner, var schedule, var command]
                || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            {
                throw new InvalidDataException("/System/tasks.db is damaged.");
            }

            var task = new ScheduledTask(id, owner, ReadSchedule(schedule), command);
            task.NextRun = task.Schedule.GetFirst(now, isStarting: true);
            _tasks.Add(id, task);
        }
    }

    /// <summary>The tasks a user may see: the own ones, or all of them for an administrator.</summary>
    public IReadOnlyList<ScheduledTask> GetVisible(Identity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);

        lock (_lock)
        {
            return [.. _tasks.Values.Where(task => identity.IsAdministrator || identity.Is(task.Owner))];
        }
    }

    /// <exception cref="ArgumentException">The command is not valid or the user has too many tasks.</exception>
    public ScheduledTask Add(UserAccount owner, TaskSchedule schedule, string command)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(command);

        if (command.Any(char.IsControl) || ShellParser.Parse(command).Items.Count == 0)
        {
            throw new ArgumentException("A task needs a command on one line.");
        }

        lock (_lock)
        {
            if (_tasks.Values.Count(task => owner.Identity.Is(task.Owner)) >= MaximumTasksPerUser)
            {
                throw new ArgumentException($"You already have {MaximumTasksPerUser} tasks.");
            }

            int id = _tasks.Count == 0 ? 1 : _tasks.Keys.Max() + 1;
            var added = new ScheduledTask(id, owner.Name, schedule, command) { NextRun = schedule.GetFirst(_clock.GetLocalNow(), isStarting: false) };
            _tasks.Add(id, added);
            Save();
            return added;
        }
    }

    /// <exception cref="ArgumentException">There is no such task, or it belongs to somebody else.</exception>
    public ScheduledTask Get(int id, Identity identity) =>
        GetVisible(identity).FirstOrDefault(task => task.Id == id) ?? throw new ArgumentException($"There is no task {id}.");

    public void Remove(ScheduledTask task)
    {
        ArgumentNullException.ThrowIfNull(task);

        lock (_lock)
        {
            if (_tasks.Remove(task.Id))
            {
                Save();
            }
        }
    }

    /// <summary>Gives the tasks of a renamed user to the new name.</summary>
    public void ReplaceOwner(string oldName, string newName) => ChangeOwner(oldName, newName);

    /// <summary>Removes the tasks of a deleted user, so that a later user of that name does not get them.</summary>
    public void RemoveOwner(string name) => ChangeOwner(name, newName: null);

    /// <summary>Plans all tasks anew after the clock or the time zone has changed.</summary>
    public void Replan()
    {
        DateTimeOffset now = _clock.GetLocalNow();
        lock (_lock)
        {
            // One that runs only once and is just running would start again.
            foreach (ScheduledTask task in _tasks.Values.Where(task => !(task.IsRunning && task.Schedule.IsOnce)))
            {
                task.NextRun = task.Schedule.GetFirst(now, isStarting: false);
            }
        }
    }

    /// <summary>Takes the tasks that have to run now and plans their next run.</summary>
    internal IReadOnlyList<ScheduledTask> TakeDue()
    {
        DateTimeOffset now = _clock.GetLocalNow();
        lock (_lock)
        {
            ScheduledTask[] due = [.. _tasks.Values.Where(task => task.NextRun <= now)];
            foreach (ScheduledTask task in due)
            {
                task.NextRun = task.Schedule.IsOnce ? null : task.Schedule.GetNext(now);
            }

            // A task that is still busy from last time is left out this time.
            return [.. due.Where(task => !task.IsRunning)];
        }
    }

    private static TaskSchedule ReadSchedule(string text)
    {
        try
        {
            return TaskSchedule.Parse(text);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("/System/tasks.db is damaged.", exception);
        }
    }

    private void ChangeOwner(string oldName, string? newName)
    {
        lock (_lock)
        {
            ScheduledTask[] affected = [.. _tasks.Values.Where(task => task.Owner.Equals(oldName, StringComparison.OrdinalIgnoreCase))];
            foreach (ScheduledTask task in affected)
            {
                _tasks.Remove(task.Id);
                if (newName is not null)
                {
                    _tasks.Add(task.Id, new ScheduledTask(task.Id, newName, task.Schedule, task.Command) { NextRun = task.NextRun });
                }
            }

            if (affected.Length > 0)
            {
                Save();
            }
        }
    }

    private void Save() =>
        _file.Save(_tasks.Values.Select(task => new[]
        {
            task.Id.ToString(CultureInfo.InvariantCulture), task.Owner, task.Schedule.Text, task.Command,
        }));
}
