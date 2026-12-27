using System.Globalization;

namespace TheSailOS.Core.Shell.Commands.Scripting;

public sealed class SleepCommand : IShellCommand
{
    private const int CheckIntervalMilliseconds = 50;
    private const double MaximumSeconds = 7 * 24 * 60 * 60;

    public string Name => "sleep";

    public string Summary => "Waits";

    public string Usage => "sleep <seconds, for example 0.5>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count != 1
            || !double.TryParse(context.Arguments[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double seconds)
            || seconds > MaximumSeconds)
        {
            return ExitCode.InvalidUsage;
        }

        long end = Environment.TickCount64 + (long)(seconds * 1000);
        while (Environment.TickCount64 < end)
        {
            context.Terminal.ThrowIfInterrupted();
            Thread.Sleep((int)Math.Clamp(end - Environment.TickCount64, 1, CheckIntervalMilliseconds));
        }

        return ExitCode.Success;
    }
}
