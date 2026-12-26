using System.Globalization;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using TheSailOS.Core.Games;

namespace TheSailOS.Desktop.Apps.Games;

public sealed class DoublingBoard : GameBoard<DoublingViewModel>
{
    /// <summary>For 2, 4, 8 and so on: from the grey of the night to the colours of the sail.</summary>
    private static readonly IBrush[] s_brushes =
    [
        .. new uint[] { 0xFF4B5563, 0xFF5B6478, 0xFF4A5FA5, 0xFF3F6FD0, 0xFF1363D2, 0xFF5B3FB0, 0xFF68217A, 0xFF8E2FA0, 0xFFB03A8C, 0xFFC2410C, 0xFFB7791F }
            .Select(color => new SolidColorBrush(Color.FromUInt32(color)).ToImmutable()),
    ];

    protected override Size Fields => new(DoublingGame.Size, DoublingGame.Size);

    protected override void Draw(DrawingContext context, Rect board, double field)
    {
        DoublingGame game = Game!.Game;
        context.DrawRectangle(GetBrush("Sail.Panel"), null, board, 8, 8);
        for (int row = 0; row < DoublingGame.Size; row++)
        {
            for (int column = 0; column < DoublingGame.Size; column++)
            {
                Rect place = GetBounds(column, row).Deflate(5);
                int tile = game[column, row];
                if (tile == 0)
                {
                    context.DrawRectangle(GetBrush("Sail.Raised"), null, place, 6, 6);
                    continue;
                }

                string text = tile.ToString(CultureInfo.InvariantCulture);
                bool isNew = (row * DoublingGame.Size) + column == game.LastAdded;
                context.DrawRectangle(
                    s_brushes[Math.Min(s_brushes.Length, (int)Math.Log2(tile)) - 1], isNew ? new Pen(GetBrush("Sail.Highlight"), 2) : null, place, 6, 6);
                DrawText(context, text, place, field * (text.Length < 3 ? 0.38 : text.Length == 3 ? 0.31 : 0.25), Brushes.White);
            }
        }
    }

    protected override bool Press(Key key, KeyModifiers modifiers)
    {
        if (key == Key.Z && modifiers == KeyModifiers.Control)
        {
            Game?.Undo();
            return true;
        }

        Direction? direction = key switch
        {
            Key.Up => Direction.Up,
            Key.Down => Direction.Down,
            Key.Left => Direction.Left,
            Key.Right => Direction.Right,
            _ => null,
        };
        if (direction is { } wanted)
        {
            Game?.Move(wanted);
        }

        return direction is not null;
    }
}
