using System.Globalization;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Sound;

namespace TheSailOS.Core.Services;

/// <summary>Rings the alarms and reminds of what is in the calendar, for everybody who is logged in.</summary>
public sealed class ReminderService(SailSystem system, SessionTable sessions, AlarmBook alarms, CalendarBook calendar, SoundPlayer sound) : SystemService
{
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromSeconds(1);

    /// <summary>After a longer gap somebody has set the clock, and nobody wants to hear all that lies between.</summary>
    private static readonly TimeSpan s_longestGap = TimeSpan.FromMinutes(5);

    /// <summary>A file may also be changed by hand or by the time machine.</summary>
    private static readonly TimeSpan s_readAgain = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, Plan> _plans = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _last;

    public override string Name => "reminders";

    public override string Description => "Rings alarms and reminds of the calendar";

    public override void Run(SailProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);
        Start();
        while (process.Sleep(s_checkInterval))
        {
            Check();
        }
    }

    /// <summary>What was due before does not count.</summary>
    internal void Start() => _last = system.Clock.GetLocalNow().DateTime;

    internal void Check()
    {
        DateTime from = _last;
        DateTime now = system.Clock.GetLocalNow().DateTime;
        _last = now;
        ShellSession[] users = [.. sessions.Entries.Select(entry => entry.Session).Where(session => session.IsActive).DistinctBy(session => session.UserName, StringComparer.OrdinalIgnoreCase)];
        foreach (string gone in _plans.Keys.Except(users.Select(session => session.UserName), StringComparer.OrdinalIgnoreCase).ToArray())
        {
            _plans.Remove(gone);
        }

        if (now <= from || now - from > s_longestGap)
        {
            return;
        }

        foreach (ShellSession session in users)
        {
            Plan plan = GetPlan(session);
            foreach (Alarm alarm in plan.Alarms.Where(alarm => IsDue(alarm.Time, alarm.RingsOn)))
            {
                Remind(session, alarm.Time, alarm.Text);
                sound.Ring();
                if (alarm.Days == AlarmDays.Once)
                {
                    SwitchOff(session, alarm);
                }
            }

            foreach (CalendarEntry entry in plan.Entries.Where(entry => entry.Time is { } time && IsDue(time, entry.IsOn)))
            {
                Remind(session, entry.Time!.Value, entry.Text);
                sound.Beep(880, 300);
            }
        }

        bool IsDue(TimeOnly time, Func<DateOnly, bool> isOn)
        {
            // At midnight the time may still belong to yesterday.
            DateOnly today = DateOnly.FromDateTime(now);
            DateOnly day = today.ToDateTime(time) <= now ? today : today.AddDays(-1);
            DateTime moment = day.ToDateTime(time);
            return moment > from && moment <= now && isOn(day);
        }
    }

    /// <summary>Only the time and the own words, so that it needs no translation.</summary>
    private void Remind(ShellSession session, TimeOnly time, string text) =>
        sessions.Notify(session.UserName, $"{time.ToString("HH:mm", CultureInfo.InvariantCulture)}  {text}".TrimEnd());

    private void SwitchOff(ShellSession session, Alarm alarm)
    {
        try
        {
            alarms.Change(session, all => all.Select(other => other == alarm ? other with { IsOn = false } : other));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The disk is full. It has rung, and that is what counts.
        }
    }

    private Plan GetPlan(ShellSession session)
    {
        int revision = alarms.Revision + calendar.Revision + system.History.Revision;
        long now = Environment.TickCount64;
        if (!_plans.TryGetValue(session.UserName, out Plan? plan) || plan.Revision != revision || now - plan.ReadAt > s_readAgain.TotalMilliseconds)
        {
            plan = new Plan(revision, now, Read(alarms), Read(calendar));
            _plans[session.UserName] = plan;
        }

        return plan;

        IReadOnlyList<T> Read<T>(UserList<T> list)
            where T : class
        {
            try
            {
                return list.Load(session);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return [];
            }
        }
    }

    private sealed record Plan(int Revision, long ReadAt, IReadOnlyList<Alarm> Alarms, IReadOnlyList<CalendarEntry> Entries);
}
