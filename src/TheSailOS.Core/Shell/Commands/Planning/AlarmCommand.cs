using System.Globalization;
using TheSailOS.Core.Planning;

namespace TheSailOS.Core.Shell.Commands.Planning;

public sealed class AlarmCommand(AlarmBook alarms) : IShellCommand
{
    private static readonly (char Letter, AlarmDays Days)[] s_days = [('d', AlarmDays.EveryDay), ('w', AlarmDays.Weekdays)];

    public string Name => "alarm";

    public string Summary => "Lists your alarms, or sets one that rings at a time";

    public string Usage => "alarm, alarm [-d every day | -w weekdays] <07:30> [text], or alarm -r <number> to remove one";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "dw", "r", out CommandOptions? options))
        {
            return ExitCode.InvalidUsage;
        }

        if (options.Has('r'))
        {
            return options.Operands.Count == 0 && options.TryGetCount('r', 0, out int number) ? Remove(context, number) : ExitCode.InvalidUsage;
        }

        if (options.Operands.Count == 0)
        {
            foreach ((int index, Alarm alarm) in alarms.Load(context.Session).Index())
            {
                string days = alarm.Days == AlarmDays.Once ? "once" : alarm.Days.ToString();
                context.Output.WriteLine(
                    $"{index + 1,3}  {alarm.Time.ToString("HH:mm", CultureInfo.InvariantCulture)}  {(alarm.IsOn ? "on " : "off")}  {days,-10}  {alarm.Text}".TrimEnd());
            }

            return ExitCode.Success;
        }

        if (!TimeOnly.TryParseExact(options.Operands[0], ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly time))
        {
            return ExitCode.InvalidUsage;
        }

        AlarmDays chosen = s_days.FirstOrDefault(pair => options.Has(pair.Letter)).Days;
        alarms.Change(context.Session, all => [.. all, new Alarm(time, chosen, string.Join(' ', options.Operands.Skip(1)), IsOn: true)]);
        return ExitCode.Success;
    }

    private int Remove(CommandContext context, int number)
    {
        if (number < 1 || number > alarms.Load(context.Session).Count)
        {
            context.Error.WriteLine($"{Name}: there is no alarm {number}");
            return ExitCode.Failure;
        }

        alarms.Change(context.Session, all => all.Where((_, index) => index != number - 1));
        return ExitCode.Success;
    }
}
