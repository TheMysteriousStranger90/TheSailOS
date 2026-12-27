namespace TheSailOS.Core.Games;

/// <summary>How large a field of Minesweeper is.</summary>
/// <param name="Name">Its name in the table of the best results.</param>
/// <param name="Width">Columns.</param>
/// <param name="Height">Rows.</param>
/// <param name="Mines">How many mines are hidden.</param>
public sealed record MineLevel(string Name, int Width, int Height, int Mines)
{
    /// <summary>From easy to hard.</summary>
    public static IReadOnlyList<MineLevel> All { get; } =
    [
        new("minesweeper-easy", 9, 9, 10),
        new("minesweeper-medium", 16, 16, 40),
        new("minesweeper-hard", 30, 16, 99),
    ];
}
