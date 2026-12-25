using System.Globalization;
using TheSailOS.Core.Scheduling;

namespace TheSailOS.Core.Tests.Scheduling;

public sealed class TaskScheduleTests
{
    private static readonly DateTimeOffset s_now = Time("2026-12-25 12:00");

    [Theory]
    [InlineData("every 10m", "every 10m", "2026-12-25 12:10")]
    [InlineData("every 90m", "every 1h30m", "2026-12-25 13:30")]
    [InlineData("daily 13:30", "daily 13:30", "2026-12-25 13:30")]
    [InlineData("daily 12:00", "daily 12:00", "2026-12-26 12:00")]
    [InlineData("daily  07:05", "daily 07:05", "2026-12-26 07:05")]
    [InlineData("at 2027-01-01 00:00", "at 2027-01-01 00:00", "2027-01-01 00:00")]
    [InlineData("at 2020-01-01 00:00", "at 2020-01-01 00:00", "2020-01-01 00:00")]
    [InlineData("startup", "startup", null)]
    public void Parse_ValidText_PlansTheFirstRun(string text, string normalized, string? first)
    {
        TaskSchedule schedule = TaskSchedule.Parse(text);

        Assert.Equal(normalized, schedule.Text);
        Assert.Equal(first is null ? null : Time(first), schedule.GetFirst(s_now, isStarting: false));
    }

    [Theory]
    [InlineData("")]
    [InlineData("every")]
    [InlineData("every 5s")]
    [InlineData("every 0m")]
    [InlineData("every 10x")]
    [InlineData("every -5m")]
    [InlineData("daily 25:00")]
    [InlineData("daily 7:30")]
    [InlineData("at 2026-02-30 10:00")]
    [InlineData("hourly")]
    public void Parse_SomethingElse_Throws(string text)
    {
        Assert.Throws<ArgumentException>(() => TaskSchedule.Parse(text));
    }

    [Theory]
    [InlineData("1h30m", 5400)]
    [InlineData("90s", 90)]
    [InlineData("2d", 172800)]
    [InlineData("", null)]
    [InlineData("5", null)]
    [InlineData("m5", null)]
    [InlineData("99999999999999d", null)]
    [InlineData("400d", null)]
    public void TryParseDuration_Text_GivesSecondsOrFails(string text, int? seconds)
    {
        Assert.Equal(seconds is not null, TimeText.TryParseDuration(text, out TimeSpan duration));
        if (seconds is not null)
        {
            Assert.Equal(seconds.Value, duration.TotalSeconds);
        }
    }

    private static DateTimeOffset Time(string text) =>
        DateTimeOffset.ParseExact(text, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
}
