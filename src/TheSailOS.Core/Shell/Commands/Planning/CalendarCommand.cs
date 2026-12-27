using System.Globalization;
using TheSailOS.Core.Planning;

namespace TheSailOS.Core.Shell.Commands.Planning;

public sealed class CalendarCommand(CalendarBook calendar, TimeProvider clock) : IShellCommand
{
    public string Name => "calendar";

    public IReadOnlyList<string> OtherNames => ["cal"];

    public string Summary => "Shows a month and what is in it, or adds an entry";

    public string Usage => "calendar [2026-12], or calendar -a <2026-12-31> [23:30] <text>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        switch (context.Arguments)
        {
            case ["-a", var date, _, ..] when TryParseDate(date, "yyyy-MM-dd", out DateOnly day):
                string[] rest = [.. context.Arguments.Skip(2)];
                TimeOnly? time = TimeOnly.TryParseExact(rest[0], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly parsed) ? parsed : null;
                string text = string.Join(' ', time is null ? rest : rest.Skip(1));
                if (text.Length == 0)
                {
                    return ExitCode.InvalidUsage;
                }

                calendar.Change(context.Session, all => [.. all, new CalendarEntry(day, time, text, Repetition.Never)]);
                return ExitCode.Success;

            case []:
                Show(context, DateOnly.FromDateTime(clock.GetLocalNow().DateTime));
                return ExitCode.Success;

            case [var month] when TryParseDate(month, "yyyy-MM", out DateOnly wanted):
                Show(context, wanted);
                return ExitCode.Success;

            default:
                return ExitCode.InvalidUsage;
        }
    }

    private static bool TryParseDate(string text, string format, out DateOnly date) =>
        DateOnly.TryParseExact(text, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private void Show(CommandContext context, DateOnly month)
    {
        IReadOnlyList<CalendarEntry> entries = calendar.Load(context.Session);
        context.Output.WriteLine($"       {month.ToString("yyyy-MM", CultureInfo.InvariantCulture)}");
        context.Output.WriteLine(" Mo  Tu  We  Th  Fr  Sa  Su");
        IReadOnlyList<DateOnly> days = CalendarMonth.GetDays(month);
        foreach (DateOnly[] week in days.Chunk(7).Where(week => week.Any(day => day.Month == month.Month)))
        {
            context.Output.WriteLine(string.Concat(week.Select(day =>
                day.Month != month.Month ? "    " : $"{day.Day,3}{(CalendarBook.GetDay(entries, day).Count > 0 ? '*' : ' ')}")).TrimEnd());
        }

        foreach (DateOnly day in days.Where(day => day.Month == month.Month))
        {
            foreach (CalendarEntry entry in CalendarBook.GetDay(entries, day))
            {
                context.Output.WriteLine($"{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}  {entry.Time?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "     "}  {entry.Text}");
            }
        }
    }
}
