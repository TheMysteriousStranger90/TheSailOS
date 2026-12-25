using System.Globalization;

namespace TheSailOS.Core.Shell.Commands;

/// <summary><c>date</c> and <c>time</c>.</summary>
public sealed class ClockCommand : IShellCommand
{
    private readonly TimeProvider _clock;
    private readonly string _format;

    private ClockCommand(TimeProvider clock, string name, string summary, string format)
    {
        _clock = clock;
        Name = name;
        Summary = summary;
        _format = format;
    }

    public string Name { get; }

    public string Summary { get; }

    public string Usage => Name;

    public static ClockCommand Date(TimeProvider clock) => new(clock, "date", "Shows the date", "yyyy-MM-dd");

    public static ClockCommand Time(TimeProvider clock) => new(clock, "time", "Shows the time of the hardware clock", "HH:mm:ss");

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Output.WriteLine(_clock.GetUtcNow().ToString(_format, CultureInfo.InvariantCulture));
        return ExitCode.Success;
    }
}
