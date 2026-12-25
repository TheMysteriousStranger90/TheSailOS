namespace TheSailOS.Core.Scheduling;

/// <summary>A command that runs by itself with the rights of its owner.</summary>
public sealed class ScheduledTask(int id, string owner, TaskSchedule schedule, string command)
{
    public int Id => id;

    public string Owner => owner;

    public TaskSchedule Schedule => schedule;

    /// <summary>Only the owner and administrators may see it.</summary>
    public string Command => command;

    public DateTimeOffset? NextRun { get; internal set; }

    public DateTimeOffset? LastRun { get; internal set; }

    public int? LastExitCode { get; internal set; }

    public bool IsRunning { get; internal set; }
}
