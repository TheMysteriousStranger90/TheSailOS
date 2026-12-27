using System.Text;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;
using TheSailOS.Core.Services;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Execution;
using TheSailOS.Core.Sound;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Scheduling;

/// <summary>
/// Starts the scheduled tasks and reports timers that ran out. The output of a task is kept in
/// <c>~/.tasks/number.txt</c> until its next run.
/// </summary>
internal sealed class SchedulerService(
    SailSystem system, ProcessTable processes, SessionTable sessions, TaskTable tasks, TimerTable timers, SoundPlayer sound, CommandInterpreter interpreter)
    : SystemService
{
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromMilliseconds(250);

    public override string Name => "scheduler";

    public override string Description => "Runs scheduled tasks and timers";

    public override void Run(SailProcess process)
    {
        do
        {
            foreach (UserTimer timer in timers.TakeDue())
            {
                sessions.Notify(timer.Owner, $"Timer {timer.Id}: {timer.Text}");
                sound.Beep(880, 300);
            }

            foreach (ScheduledTask task in tasks.TakeDue())
            {
                StartTask(task);
            }
        }
        while (process.Sleep(s_checkInterval));
    }

    /// <summary>Starts a task now, in addition to its schedule.</summary>
    public void StartTask(ScheduledTask task)
    {
        task.IsRunning = true;
        try
        {
            processes.Start($"task-{task.Id}", task.Owner, ProcessKind.Task, process => Execute(task, process));
        }
        catch (InvalidOperationException exception)
        {
            task.IsRunning = false;
            system.Log.Write(EventLevel.Error, Identity.SystemName, $"Task {task.Id} was not started: {exception.Message}");
        }
    }

    private void Execute(ScheduledTask task, SailProcess process)
    {
        try
        {
            if (system.Users.Find(task.Owner) is not { IsDisabled: false } account)
            {
                system.Log.Write(EventLevel.Warning, Identity.SystemName, $"Task {task.Id} was not started: the account of its owner is not active");
                return;
            }

            using var output = new OutputBuffer();
            var session = new ShellSession(system.Users, account.Name) { IsAway = true };
            var terminal = new ShellTerminal(output, output, new BackgroundPrompt())
            {
                IsInteractive = false,
                IsInterrupted = () => process.IsCancelled || !session.IsActive,
            };
            var frame = new ShellFrame($"task-{task.Id}", [], depth: 1);
            int exitCode = interpreter.Execute(task.Command, terminal, session, frame);
            session.End();

            task.LastRun = process.Started;
            task.LastExitCode = exitCode;
            SaveOutput(task, account, output.ToString());
            system.Log.Write(EventLevel.Info, account.Name, $"Task {task.Id} finished with exit code {exitCode}");
            if (exitCode != ExitCode.Success)
            {
                sessions.Notify(account.Name, $"Task {task.Id} failed with exit code {exitCode}. See ~/.tasks/{task.Id}.txt");
            }
        }
        finally
        {
            task.IsRunning = false;
            if (task.Schedule.IsOnce)
            {
                tasks.Remove(task);
            }
        }
    }

    private void SaveOutput(ScheduledTask task, UserAccount account, string output)
    {
        SailPath directory = account.HomeDirectory.Combine(".tasks");
        try
        {
            lock (system.Store.SyncRoot)
            {
                if (!system.Files.List(account.Identity, account.HomeDirectory).Any(entry => entry.Name.Equals(directory.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    system.Files.CreateDirectory(account.Identity, directory);
                }

                system.Files.WriteAllBytes(account.Identity, directory.Combine($"{task.Id}.txt"), Encoding.UTF8.GetBytes(output));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            system.Log.Write(EventLevel.Warning, account.Name, $"The output of task {task.Id} could not be saved: {exception.Message}");
        }
    }
}
