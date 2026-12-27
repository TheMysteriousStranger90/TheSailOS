namespace TheSailOS.Core.Shell.Editing;

/// <summary>
/// A picture made of characters. Only what has changed since the last <see cref="Show"/> is written to the
/// screen, so moving things do not flicker.
/// </summary>
internal sealed class TextFrame
{
    private readonly ILineScreen _screen;
    private readonly (char Character, ConsoleColor Color)[,] _shown;
    private readonly (char Character, ConsoleColor Color)[,] _cells;

    /// <summary>Clears the screen and uses at most the given size. The last column stays empty, because writing there moves the cursor on.</summary>
    public TextFrame(ILineScreen screen, int maximumWidth = int.MaxValue, int maximumHeight = int.MaxValue)
    {
        _screen = screen;
        Width = Math.Min(screen.Width - 1, maximumWidth);
        Height = Math.Min(screen.Height - 1, maximumHeight);
        _shown = new (char, ConsoleColor)[Height, Width];
        _cells = new (char, ConsoleColor)[Height, Width];
        Clear();
        Array.Copy(_cells, _shown, _cells.Length);
        screen.Clear();
    }

    public int Width { get; }

    public int Height { get; }

    public void Clear()
    {
        for (int row = 0; row < Height; row++)
        {
            for (int column = 0; column < Width; column++)
            {
                _cells[row, column] = (' ', ConsoleColor.White);
            }
        }
    }

    /// <summary>Puts text into the picture; what does not fit is cut off.</summary>
    public void Put(int column, int row, string text, ConsoleColor color = ConsoleColor.White)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (row >= 0 && row < Height && column + i >= 0 && column + i < Width)
            {
                _cells[row, column + i] = (text[i], color);
            }
        }
    }

    public void Show()
    {
        for (int row = 0; row < Height; row++)
        {
            for (int column = 0; column < Width; column++)
            {
                if (_cells[row, column] == _shown[row, column])
                {
                    continue;
                }

                // Neighbours with the same colour go together.
                int end = column;
                ConsoleColor color = _cells[row, column].Color;
                var text = new global::System.Text.StringBuilder();
                while (end < Width && _cells[row, end].Color == color && _cells[row, end] != _shown[row, end])
                {
                    text.Append(_cells[row, end].Character);
                    _shown[row, end] = _cells[row, end];
                    end++;
                }

                _screen.SetCursor(column, row);
                _screen.Write(text.ToString(), color);
                column = end - 1;
            }
        }
    }
}
