using System.Diagnostics.CodeAnalysis;

namespace TheSailOS.Core.Logging;

/// <param name="Time">As it stands in the log, in local time.</param>
/// <param name="Level">How serious it is.</param>
/// <param name="User">Who caused it.</param>
/// <param name="Message">What happened.</param>
public sealed record LogEvent(string Time, EventLevel Level, string User, string Message)
{
    internal static bool TryParse(string line, [NotNullWhen(true)] out LogEvent? result)
    {
        result = line.Split('\t') is [var time, var level, var user, var message] && Enum.TryParse(level, out EventLevel parsed)
            ? new LogEvent(time, parsed, user, message)
            : null;
        return result is not null;
    }
}
