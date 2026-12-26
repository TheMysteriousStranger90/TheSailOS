using System.Globalization;
using System.Text;
using TheSailOS.Core.Consoles;

namespace TheSailOS.Core.Network.Remote;

/// <summary>
/// Sends what has changed on a screen to a terminal somewhere else, in the language of the VT100. Commands may write as
/// much as they like: what was overwritten before anybody could see it is never sent.
/// </summary>
internal sealed class TelnetPainter(TerminalScreen screen)
{
    /// <summary>The colours of the console in the order of <see cref="ConsoleColor"/>, as a VT100 counts them.</summary>
    private static readonly int[] s_colors = [30, 34, 32, 36, 31, 35, 33, 37, 90, 94, 92, 96, 91, 95, 93, 97];
    private static readonly TerminalCell s_empty = new(' ', ConsoleColor.Gray);

    private TerminalCell[][] _sent = [];
    private int _width;
    private int _left = -1;
    private int _top = -1;
    private bool _isCursorVisible = true;
    private ConsoleColor _color = ConsoleColor.Gray;

    /// <returns>What has to be sent, or empty if nothing has changed.</returns>
    public string Paint()
    {
        var text = new StringBuilder();
        int width = screen.Width;
        int height = screen.Height;
        if (width != _width || height != _sent.Length)
        {
            _width = width;
            _sent = CreateRows(height);
            text.Append("\u001b[0m\u001b[2J");
            (_left, _top, _color) = (-1, -1, ConsoleColor.Gray);
        }

        TerminalCell[][] rows = CreateRows(height);
        int first = screen.HistoryCount;
        for (int row = 0; row < height; row++)
        {
            screen.CopyLine(first + row, rows[row]);
        }

        Scroll(rows, text);
        for (int row = 0; row < height; row++)
        {
            PaintRow(row, _sent[row], rows[row], text);
        }

        _sent = rows;
        MoveTo(screen.CursorLeft, screen.CursorTop, text);
        if (screen.IsCursorVisible != _isCursorVisible)
        {
            _isCursorVisible = screen.IsCursorVisible;
            text.Append(_isCursorVisible ? "\u001b[?25h" : "\u001b[?25l");
        }

        return text.ToString();
    }

    private TerminalCell[][] CreateRows(int height)
    {
        var rows = new TerminalCell[height][];
        for (int i = 0; i < height; i++)
        {
            rows[i] = new TerminalCell[_width];
            Array.Fill(rows[i], s_empty);
        }

        return rows;
    }

    /// <summary>Lets the terminal move its lines up, so that it keeps those that leave at the top.</summary>
    private void Scroll(TerminalCell[][] rows, StringBuilder text)
    {
        int best = 0;
        int bestCount = Count(0);
        for (int step = 1; step < rows.Length; step++)
        {
            int count = Count(step);
            if (count > bestCount)
            {
                (best, bestCount) = (step, count);
            }
        }

        if (best == 0)
        {
            return;
        }

        MoveTo(0, rows.Length - 1, text);
        text.Append('\n', best);
        TerminalCell[][] moved = CreateRows(rows.Length);
        Array.Copy(_sent, best, moved, 0, rows.Length - best);
        _sent = moved;

        // Only lines with something in them count: empty ones fit everywhere.
        int Count(int step)
        {
            int count = 0;
            for (int row = 0; row + step < rows.Length; row++)
            {
                count += rows[row].AsSpan().ContainsAnyExcept(s_empty) && rows[row].AsSpan().SequenceEqual(_sent[row + step]) ? 1 : 0;
            }

            return count;
        }
    }

    private void PaintRow(int row, TerminalCell[] sent, TerminalCell[] wanted, StringBuilder text)
    {
        int end = wanted.Length;
        while (end > 0 && wanted[end - 1] == s_empty)
        {
            end--;
        }

        for (int column = 0; column < end; column++)
        {
            if (wanted[column] == sent[column])
            {
                continue;
            }

            MoveTo(column, row, text);
            Paint(wanted[column], text);
        }

        // The rest of the line is empty now.
        if (sent.AsSpan(end).ContainsAnyExcept(s_empty))
        {
            MoveTo(end, row, text);
            Use(ConsoleColor.Gray, text);
            text.Append("\u001b[K");
        }
    }

    private void Paint(TerminalCell cell, StringBuilder text)
    {
        // The colour of a space cannot be seen.
        if (cell.Character != ' ')
        {
            Use(cell.Color, text);
        }

        text.Append(char.IsControl(cell.Character) ? '?' : cell.Character);
        _left++;

        // At the end of a line terminals disagree about where the cursor is.
        if (_left >= _width)
        {
            _left = -1;
        }
    }

    private void Use(ConsoleColor color, StringBuilder text)
    {
        if (color != _color)
        {
            _color = color;
            text.Append(CultureInfo.InvariantCulture, $"\u001b[{s_colors[(int)color]}m");
        }
    }

    private void MoveTo(int left, int top, StringBuilder text)
    {
        if (left != _left || top != _top)
        {
            (_left, _top) = (left, top);
            text.Append(CultureInfo.InvariantCulture, $"\u001b[{top + 1};{left + 1}H");
        }
    }
}
