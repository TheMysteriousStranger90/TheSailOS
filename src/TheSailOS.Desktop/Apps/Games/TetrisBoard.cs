using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using TheSailOS.Core.Games;

namespace TheSailOS.Desktop.Apps.Games;

/// <summary>The board and, to the right of it, the next piece.</summary>
public sealed class TetrisBoard : GameBoard<TetrisViewModel>
{
    private const int NextLeft = TetrisGame.Width + 1;
    private const int NextWidth = 4;

    /// <summary>One for each piece. They have to be told apart at a glance, so they do not follow the accent.</summary>
    private static readonly IBrush[] s_brushes =
    [
        .. new uint[] { 0xFF2BB3C0, 0xFFE3B341, 0xFFA855F7, 0xFF4CAF6A, 0xFFE05A6B, 0xFF4F83F1, 0xFFE58A3C }
            .Select(color => new SolidColorBrush(Color.FromUInt32(color)).ToImmutable()),
    ];

    protected override Size Fields => new(NextLeft + NextWidth, TetrisGame.Height);

    protected override void Draw(DrawingContext context, Rect board, double field)
    {
        TetrisGame game = Game!.Game;
        context.DrawRectangle(GetBrush("Sail.Panel"), null, new Rect(board.TopLeft, new Size(TetrisGame.Width * field, board.Height)), 6, 6);
        for (int row = 0; row < TetrisGame.Height; row++)
        {
            for (int column = 0; column < TetrisGame.Width; column++)
            {
                if (game[column, row] is > 0 and var piece)
                {
                    DrawBlock(context, GetBounds(column, row), piece);
                }
            }
        }

        if (!game.IsOver)
        {
            var outline = new Pen(s_brushes[game.FallingPiece - 1], 1.5);
            foreach (Cell cell in game.Shadow)
            {
                context.DrawRectangle(null, outline, GetBounds(cell.Column, cell.Row).Deflate(2), 3, 3);
            }

            foreach (Cell cell in game.Falling)
            {
                DrawBlock(context, GetBounds(cell.Column, cell.Row), game.FallingPiece);
            }
        }

        context.DrawRectangle(GetBrush("Sail.Panel"), null, new Rect(GetBounds(NextLeft, 0).TopLeft, new Size(NextWidth * field, 3 * field)), 6, 6);
        IReadOnlyList<Cell> next = TetrisGame.GetShape(game.NextPiece);
        double free = NextWidth - 1 - next.Max(cell => cell.Column);
        foreach (Cell cell in next)
        {
            DrawBlock(context, GetBounds(NextLeft + cell.Column, cell.Row).Translate(new Vector(free * field / 2, field * 0.5)), game.NextPiece);
        }
    }

    protected override bool Press(Key key, KeyModifiers modifiers)
    {
        switch (key)
        {
            case Key.Left:
                Game?.Move(-1);
                return true;
            case Key.Right:
                Game?.Move(1);
                return true;
            case Key.Up:
                Game?.Rotate();
                return true;
            case Key.Down:
                Game?.Fall();
                return true;
            case Key.Space:
                Game?.Drop();
                return true;
            default:
                return false;
        }
    }

    private static void DrawBlock(DrawingContext context, Rect place, int piece) =>
        context.DrawRectangle(s_brushes[piece - 1], null, place.Deflate(1), 3, 3);
}
