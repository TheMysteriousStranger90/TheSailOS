namespace TheSailOS.Core;

/// <summary>Builds the start-up logo for a text console of any width.</summary>
public static class BootBanner
{
    private static readonly string[] s_logo =
    [
        @" _____ _          ____        _ _  ___  ____",
        @"|_   _| |__   ___/ ___|  __ _(_) |/ _ \/ ___|",
        @"  | | | '_ \ / _ \___ \ / _` | | | | | \___ \",
        @"  | | | | | |  __/___) | (_| | | | |_| |___) |",
        @"  |_| |_| |_|\___|____/ \__,_|_|_|\___/|____/",
    ];

    private static readonly int s_logoWidth = s_logo.Max(line => line.Length);

    /// <returns>Lines shorter than <paramref name="consoleWidth"/>: the console wraps a line that fills it.</returns>
    public static IReadOnlyList<string> Render(int consoleWidth)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(consoleWidth);

        const string Title = $"{ProductInfo.Name} {ProductInfo.Version}";
        int available = Math.Max(1, consoleWidth - 1);

        if (available < s_logoWidth)
        {
            return [Title[..Math.Min(Title.Length, available)]];
        }

        string logoMargin = Margin(available, s_logoWidth);
        return
        [
            .. s_logo.Select(line => logoMargin + line),
            "",
            Margin(available, Title.Length) + Title,
        ];
    }

    private static string Margin(int available, int contentWidth) => new(' ', (available - contentWidth) / 2);
}
