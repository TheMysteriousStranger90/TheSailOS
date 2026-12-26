using System.Globalization;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Scheduling;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>The scheduled commands of the user, for administrators those of all users.</summary>
public sealed class TasksSection : SettingsSection
{
    private readonly HeadingRow _heading;

    public TasksSection(SettingsViewModel owner)
        : base(owner)
    {
        _heading = Add(new HeadingRow(static texts => texts.Settings.TaskList));
        Add(new FormRow(
            static texts => texts.Settings.NewTask,
            () => Texts.Create,
            AddAsync,
            new FieldViewModel("task-time", () => Texts.When),
            new FieldViewModel("task-command", () => Texts.Command) { Width = 300 }));
    }

    public override void Refresh()
    {
        IReadOnlyList<ScheduledTask> tasks = Runtime.Tasks.GetVisible(Desktop.Session.Identity);
        Sync(_heading, string.Join(' ', tasks.Select(task => $"{task.Id}{task.Owner}")), () => tasks.Select(CreateRow));
        base.Refresh();
    }

    private ButtonRow CreateRow(ScheduledTask task) => new(
        texts => new SettingText(task.Command, $"{task.Id}, {task.Owner}, {task.Schedule.Text}. {DescribeNextRun(task, texts)}"),
        new RowButton($"run-{task.Id}", () => Texts.RunNow, () => Owner.RunAsync(() => Runtime.StartTask(task))),
        new RowButton($"remove-{task.Id}", () => Texts.Delete, () => Owner.RunAsync(() =>
        {
            Runtime.Tasks.Remove(task);
            Log($"Task {task.Id} removed");
        })));

    private string DescribeNextRun(ScheduledTask task, TextSet texts) =>
        task.IsRunning ? texts.Settings.Running
        : task.NextRun is { } next ? TextSet.Format(
            texts.Settings.NextRun, TimeZoneInfo.ConvertTime(next, Runtime.Clock.LocalTimeZone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
        : texts.Settings.AtNextStart;

    private async Task<string?> AddAsync(IReadOnlyList<string> fields)
    {
        TaskSchedule schedule;
        try
        {
            schedule = TaskSchedule.Parse(fields[0]);
        }
        catch (ArgumentException)
        {
            return Texts.ScheduleInvalid;
        }

        return await Owner.RunAsync(() => Log($"Task {Runtime.Tasks.Add(Desktop.Session.Account, schedule, fields[1]).Id} added"))
            ? null
            : Owner.TakeMessage();
    }

    /// <summary>Without the command: it may contain a password.</summary>
    private void Log(string message) => Runtime.System.Log.Write(EventLevel.Info, Desktop.Session.UserName, message);
}
