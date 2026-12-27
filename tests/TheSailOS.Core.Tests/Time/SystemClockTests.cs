using TheSailOS.Core.Scheduling;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Core.Time;

namespace TheSailOS.Core.Tests.Time;

public sealed class SystemClockTests : IDisposable
{
    private readonly TemporarySystem _volume = new();

    private SystemClock Clock => _volume.System.Clock;

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(60, 0, 60)]
    [InlineData(60, 1, 120)]
    [InlineData(-210, 0, -210)]
    [InlineData(14 * 60, 1, 14 * 60)]
    public void GetLocalNow_ZoneAndSummerTime_AreAdded(int zoneMinutes, int summer, int expectedMinutes)
    {
        _volume.System.Settings.Set("time.zone-minutes", zoneMinutes);
        _volume.System.Settings.Set("time.summer", summer);

        DateTimeOffset now = Clock.GetLocalNow();

        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), now.Offset);
        Assert.Equal(_volume.Clock.GetUtcNow(), now);
    }

    [Fact]
    public void Set_LocalTime_IsKeptAndGoesOn()
    {
        _volume.System.Settings.Set("time.zone-minutes", 120);

        Clock.Set(new DateTime(2030, 5, 17, 9, 30, 0));
        _volume.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(new DateTimeOffset(2030, 5, 17, 9, 35, 0, TimeSpan.FromHours(2)), Clock.GetLocalNow());
        Assert.Equal(Clock.GetUtcNow(), _volume.Reopen().Clock.GetUtcNow());
    }

    [Theory]
    [InlineData(-7200, 120)]
    [InlineData(-7170, 120)]
    [InlineData(12600, -210)]
    [InlineData(-20700, 345)]
    [InlineData(5, 0)]
    [InlineData(-1300, 0)]
    [InlineData(-86400 * 30, 0)]
    public void FollowHardwareClock_LocalTime_BecomesTheZone(int correction, int expectedMinutes)
    {
        Clock.Correct(TimeSpan.FromSeconds(correction));

        Assert.Equal(expectedMinutes != 0, Clock.FollowHardwareClock());

        Assert.Equal(expectedMinutes, _volume.System.Settings["time.zone-minutes"]);
        Assert.Equal(1, _volume.System.Settings["time.zone-automatic"]);
    }

    [Fact]
    public void FollowHardwareClock_SomebodyHasChosenAZone_LeavesIt()
    {
        _volume.System.Settings.Set("time.zone-minutes", 60, "root");
        Clock.Correct(TimeSpan.FromHours(-3));

        Assert.False(Clock.FollowHardwareClock());
        Assert.Equal(60, _volume.System.Settings["time.zone-minutes"]);
        Assert.Equal(0, _volume.System.Settings["time.zone-automatic"]);
    }

    [Fact]
    public void Set_TimeOutOfReach_ChangesNothing()
    {
        DateTimeOffset before = Clock.GetUtcNow();

        Assert.Throws<ArgumentException>(() => Clock.Set(new DateTime(9000, 1, 1)));

        Assert.Equal(before, Clock.GetUtcNow());
    }

    [Fact]
    public void Set_WithTimersAndTasks_MovesOnlyTheTasks()
    {
        using var shell = new ShellHarness();
        SystemRuntime runtime = shell.Runtime;
        shell.LogInAs("anna");
        UserTimer timer = runtime.Timers.Add("anna", TimeSpan.FromMinutes(5), "tea");
        ScheduledTask task = runtime.Tasks.Add(shell.Session!.Account, TaskSchedule.Parse("daily 07:30"), "echo hi");

        runtime.System.Settings.Set("time.zone-minutes", 180);
        runtime.Clock.Set(new DateTime(2031, 1, 1, 7, 0, 0));

        Assert.Equal(TimeSpan.FromMinutes(5), timer.Due - runtime.Timers.Now);
        Assert.Equal(new DateTimeOffset(2031, 1, 1, 7, 30, 0, TimeSpan.FromHours(3)), task.NextRun);
    }

    [Fact]
    public void SetTimeCommand_SetsWhatDateShows()
    {
        using var shell = new ShellHarness();

        Assert.Equal(ExitCode.Denied, shell.LogInAs("anna").Execute("settime 2031-02-03 04:05"));
        Assert.Equal(ExitCode.Success, shell.LogInAs("root").Execute("settime 2031-02-03 04:05"));
        Assert.Equal(ExitCode.InvalidUsage, shell.Execute("settime 2031-02-30 04:05"));

        shell.Execute("date");
        Assert.Contains("2031-02-03", shell.Output, StringComparison.Ordinal);
    }

    public void Dispose() => _volume.Dispose();
}
