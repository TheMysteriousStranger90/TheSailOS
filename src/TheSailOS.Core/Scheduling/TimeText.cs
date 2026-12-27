using System.Globalization;

namespace TheSailOS.Core.Scheduling;

/// <summary>Reads and writes durations such as <c>90s</c>, <c>10m</c> or <c>1h30m</c>.</summary>
public static class TimeText
{
    private static readonly TimeSpan s_maximum = TimeSpan.FromDays(365);

    public static bool TryParseDuration(string text, out TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(text);

        duration = TimeSpan.Zero;
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsAsciiDigit(text[i]))
            {
                continue;
            }

            if (!int.TryParse(text.AsSpan(start, i - start), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
            {
                return false;
            }

            TimeSpan? unit = text[i] switch
            {
                's' => TimeSpan.FromSeconds(1),
                'm' => TimeSpan.FromMinutes(1),
                'h' => TimeSpan.FromHours(1),
                'd' => TimeSpan.FromDays(1),
                _ => null,
            };
            if (unit is null || number > s_maximum / unit.Value)
            {
                return false;
            }

            duration += number * unit.Value;
            start = i + 1;
        }

        return start == text.Length && duration > TimeSpan.Zero && duration <= s_maximum;
    }

    public static string Format(TimeSpan duration)
    {
        string text = string.Concat(
            Part(duration.Days, 'd'), Part(duration.Hours, 'h'), Part(duration.Minutes, 'm'), Part(duration.Seconds, 's'));
        return text.Length == 0 ? "0s" : text;

        static string Part(int number, char unit) => number == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{number}{unit}");
    }
}
