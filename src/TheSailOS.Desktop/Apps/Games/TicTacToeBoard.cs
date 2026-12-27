using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using TheSailOS.Core.Games;

namespace TheSailOS.Desktop.Apps.Games;

public sealed class TicTacToeBoard : GameBoard<TicTacToeViewModel>
{
    private const int Size = 3;

    protected override Size Fields => new(Size, Size);

    protected override void Draw(DrawingContext context, Rect board, double field)
    {
        TicTacToeGame game = Game!.Game;
        IBrush line = GetBrush("Sail.Hover");
        for (int i = 1; i < Size; i++)
        {
            context.DrawRectangle(line, null, new Rect(board.X + (i * field) - 2, board.Y + 8, 4, board.Height - 16), 2, 2);
            context.DrawRectangle(line, null, new Rect(board.X + 8, board.Y + (i * field) - 2, board.Width - 16, 4), 2, 2);
        }

        for (int place = 0; place < game.Board.Count; place++)
        {
            Rect bounds = GetBounds(place % Size, place / Size);
            if (game.WinningLine.Contains(place))
            {
                context.DrawRectangle(GetBrush("Sail.Selection"), null, bounds.Deflate(6), 8, 8);
            }

            Rect mark = bounds.Deflate(field * 0.27);
            if (game.Board[place] == TicTacToeGame.Player)
            {
                var pen = new Pen(GetBrush("Sail.Highlight"), field * 0.09, lineCap: PenLineCap.Round);
                context.DrawLine(pen, mark.TopLeft, mark.BottomRight);
                context.DrawLine(pen, mark.TopRight, mark.BottomLeft);
            }
            else if (game.Board[place] == TicTacToeGame.Computer)
            {
                context.DrawEllipse(null, new Pen(GetBrush("Sail.Code.Number"), field * 0.09), mark.Center, mark.Width / 2, mark.Height / 2);
            }
        }
    }

    protected override void Click(int column, int row, bool isRight)
    {
        if (Game is { IsOver: true } finished)
        {
            finished.StartNew();
        }
        else
        {
            Game?.Play((row * Size) + column);
        }
    }

    /// <summary>The number keys lie like the fields: 7 is the top left one.</summary>
    protected override bool Press(Key key, KeyModifiers modifiers)
    {
        int digit = key is >= Key.D1 and <= Key.D9 ? key - Key.D1 : key is >= Key.NumPad1 and <= Key.NumPad9 ? key - Key.NumPad1 : -1;
        if (digit >= 0)
        {
            Game?.Play(((Size - 1 - (digit / Size)) * Size) + (digit % Size));
        }

        return digit >= 0;
    }
}
