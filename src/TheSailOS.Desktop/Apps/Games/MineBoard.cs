using System.Globalization;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using TheSailOS.Core.Games;

namespace TheSailOS.Desktop.Apps.Games;

public sealed class MineBoard : GameBoard<MineViewModel>
{
    /// <summary>The colours of the numbers 1 to 8, in <c>Colors.axaml</c>.</summary>
    private static readonly string[] s_numbers =
        ["Sail.Code.Name", "Sail.Code.Quoted", "Sail.Danger", "Sail.Code.Keyword", "Sail.Code.Number", "Sail.Highlight", "Sail.Text", "Sail.Muted"];

    protected override Size Fields => Game is { Game.Level: var level } ? new Size(level.Width, level.Height) : new Size(1, 1);

    protected override void Draw(DrawingContext context, Rect board, double field)
    {
        MineGame game = Game!.Game;
        IBrush closed = GetBrush("Sail.Hover");
        IBrush open = GetBrush("Sail.Panel");
        for (int row = 0; row < game.Level.Height; row++)
        {
            for (int column = 0; column < game.Level.Width; column++)
            {
                var cell = new Cell(column, row);
                Rect place = GetBounds(column, row).Deflate(1);
                bool isShownMine = game.HasMine(cell) && game.IsOver && !game.HasFlag(cell);
                context.DrawRectangle(cell == game.Exploded ? GetBrush("Sail.Danger") : game.IsOpen(cell) || isShownMine ? open : closed, null, place, 3, 3);
                if (isShownMine)
                {
                    context.DrawEllipse(GetBrush("Sail.Text"), null, place.Center, field * 0.24, field * 0.24);
                }
                else if (game.HasFlag(cell))
                {
                    DrawFlag(context, place, field);
                }
                else if (game.IsOpen(cell) && game.CountMines(cell) is > 0 and var count)
                {
                    DrawText(context, count.ToString(CultureInfo.InvariantCulture), place, field * 0.6, GetBrush(s_numbers[count - 1]));
                }
            }
        }

        if (Game.Cursor is { } cursor && IsFocused)
        {
            context.DrawRectangle(null, new Pen(GetBrush("Sail.Highlight"), 2), GetBounds(cursor.Column, cursor.Row).Deflate(1), 3, 3);
        }
    }

    protected override void Click(int column, int row, bool isRight)
    {
        if (isRight)
        {
            Game?.ToggleFlag(new Cell(column, row));
        }
        else
        {
            Game?.Open(new Cell(column, row));
        }
    }

    /// <summary>The arrows choose a field, Space opens it and F sets a flag.</summary>
    protected override bool Press(Key key, KeyModifiers modifiers)
    {
        switch (key)
        {
            case Key.Left:
                Game?.MoveCursor(-1, 0);
                return true;
            case Key.Right:
                Game?.MoveCursor(1, 0);
                return true;
            case Key.Up:
                Game?.MoveCursor(0, -1);
                return true;
            case Key.Down:
                Game?.MoveCursor(0, 1);
                return true;
            case Key.Space or Key.Enter when Game?.Cursor is { } cell:
                Game.Open(cell);
                return true;
            case Key.F when Game?.Cursor is { } flagged:
                Game.ToggleFlag(flagged);
                return true;
            default:
                return false;
        }
    }

    private void DrawFlag(DrawingContext context, Rect place, double field)
    {
        context.FillRectangle(GetBrush("Sail.Text"), new Rect(place.X + (field * 0.32), place.Y + (field * 0.18), Math.Max(1.5, field * 0.07), field * 0.6));
        var cloth = new StreamGeometry();
        using (StreamGeometryContext geometry = cloth.Open())
        {
            geometry.BeginFigure(new Point(place.X + (field * 0.38), place.Y + (field * 0.16)), isFilled: true);
            geometry.LineTo(new Point(place.X + (field * 0.76), place.Y + (field * 0.31)));
            geometry.LineTo(new Point(place.X + (field * 0.38), place.Y + (field * 0.47)));
            geometry.EndFigure(isClosed: true);
        }

        context.DrawGeometry(GetBrush("Sail.Danger"), null, cloth);
    }
}
