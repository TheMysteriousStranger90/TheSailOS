using TheSailOS.Core.Games;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Shell.Commands.Games;

public sealed class TetrisCommand(HighScoreTable scores) : IShellCommand
{
    private static readonly ConsoleColor[] s_colors =
    [
        ConsoleColor.Black, ConsoleColor.Cyan, ConsoleColor.Yellow, ConsoleColor.Magenta, ConsoleColor.Green, ConsoleColor.Red, ConsoleColor.Blue, ConsoleColor.DarkYellow,
    ];

    public string Name => "tetris";

    public string Summary => "Tetris: arrows move, Up turns, Space drops, Escape ends";

    public string Usage => "tetris";

    public bool RequiresScreen => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ILineScreen screen = context.Screen;
        var game = new TetrisGame(Random.Shared);
        var frame = new TextFrame(screen, 48, TetrisGame.Height + 3);
        GameScreen.Play(
            screen,
            context.Terminal,
            () => game.FallInterval,
            key => Press(game, key),
            () => game.Fall(),
            () => Draw(game, frame),
            () => game.IsOver);
        GameScreen.Finish(context, scores, "tetris", game.Score, $"Tetris: {game.Score} points, {game.Lines} lines");
        return ExitCode.Success;
    }

    private static void Press(TetrisGame game, ConsoleKey key)
    {
        switch (key)
        {
            case ConsoleKey.LeftArrow:
                game.Move(-1);
                break;
            case ConsoleKey.RightArrow:
                game.Move(1);
                break;
            case ConsoleKey.UpArrow:
                game.Rotate();
                break;
            case ConsoleKey.DownArrow:
                game.Fall();
                break;
            case ConsoleKey.Spacebar:
                game.Drop();
                break;
        }
    }

    private static void Draw(TetrisGame game, TextFrame frame)
    {
        const int InfoColumn = (2 * TetrisGame.Width) + 5;

        frame.Clear();
        GameScreen.DrawBorder(frame, 2 * TetrisGame.Width, TetrisGame.Height);
        for (int row = 0; row < TetrisGame.Height; row++)
        {
            for (int column = 0; column < TetrisGame.Width; column++)
            {
                if (game[column, row] is > 0 and var piece)
                {
                    DrawBlock(frame, 1 + (2 * column), 1 + row, piece);
                }
            }
        }

        foreach (Cell cell in game.Falling)
        {
            DrawBlock(frame, 1 + (2 * cell.Column), 1 + cell.Row, game.FallingPiece);
        }

        frame.Put(InfoColumn, 1, $"Score: {game.Score}", ConsoleColor.Cyan);
        frame.Put(InfoColumn, 2, $"Lines: {game.Lines}", ConsoleColor.Cyan);
        frame.Put(InfoColumn, 3, $"Level: {game.Level}", ConsoleColor.Cyan);
        frame.Put(InfoColumn, 5, "Next:", ConsoleColor.Cyan);
        foreach (Cell cell in TetrisGame.GetShape(game.NextPiece))
        {
            DrawBlock(frame, InfoColumn + (2 * cell.Column), 7 + cell.Row, game.NextPiece);
        }

        frame.Put(0, TetrisGame.Height + 2, game.IsOver ? GameScreen.OverText : "", ConsoleColor.Cyan);
        frame.Show();
    }

    private static void DrawBlock(TextFrame frame, int column, int row, int piece) => frame.Put(column, row, "[]", s_colors[piece]);
}
