using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using TheSailOS.Core.Games;

namespace TheSailOS.Desktop.Apps.Games;

public sealed class SnakeBoard : GameBoard<SnakeViewModel>
{
    protected override Size Fields => Game is { Game: var game } ? new Size(game.Width, game.Height) : new Size(1, 1);

    protected override void Draw(DrawingContext context, Rect board, double field)
    {
        SnakeGame game = Game!.Game;
        context.DrawRectangle(GetBrush("Sail.Panel"), null, board, 6, 6);
        Rect food = GetBounds(game.Food.Column, game.Food.Row);
        context.DrawEllipse(GetBrush("Sail.Danger"), null, food.Center, field * 0.36, field * 0.36);

        // One line through the middle of all fields, so that the snake bends instead of being a row of boxes.
        Cell[] cells = [.. game.Snake];
        var body = new StreamGeometry();
        using (StreamGeometryContext line = body.Open())
        {
            line.BeginFigure(GetBounds(cells[0].Column, cells[0].Row).Center, isFilled: false);
            foreach (Cell cell in cells.Skip(1))
            {
                line.LineTo(GetBounds(cell.Column, cell.Row).Center);
            }

            line.EndFigure(isClosed: false);
        }

        IBrush skin = GetBrush("Sail.Code.Quoted");
        context.DrawGeometry(null, new Pen(skin, field * 0.72, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), body);
        Point head = GetBounds(game.Head.Column, game.Head.Row).Center;
        context.DrawEllipse(skin, null, head, field * 0.46, field * 0.46);

        // The eyes look where it goes.
        Cell neck = cells[1];
        var forward = new Vector(game.Head.Column - neck.Column, game.Head.Row - neck.Row);
        var aside = new Vector(-forward.Y, forward.X);
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            context.DrawEllipse(GetBrush("Sail.Surface"), null, head + (forward * field * 0.14) + (aside * side * field * 0.19), field * 0.09, field * 0.09);
        }
    }

    protected override bool Press(Key key, KeyModifiers modifiers)
    {
        Direction? direction = key switch
        {
            Key.Up or Key.W => Direction.Up,
            Key.Down or Key.S => Direction.Down,
            Key.Left or Key.A => Direction.Left,
            Key.Right or Key.D => Direction.Right,
            _ => null,
        };
        if (direction is { } wanted)
        {
            Game?.Turn(wanted);
        }
        else if (key == Key.Space)
        {
            Game?.TogglePause();
        }
        else
        {
            return false;
        }

        return true;
    }
}
