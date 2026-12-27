using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using TheSailOS.Core.Consoles;
using TheSailOS.Desktop.Controls;

namespace TheSailOS.Desktop.Apps.Terminal;

/// <summary>One line of a <see cref="TerminalView"/>. It keeps what it shows and draws itself again only when that changes.</summary>
internal sealed class TerminalRow : Control
{
    public const int NoCursor = -1;

    private static readonly ImmutableSolidColorBrush s_selection = new(Color.Parse("#4B3A66"));
    private static readonly ImmutableSolidColorBrush s_cursor = new(Color.Parse("#C084FC"));

    /// <summary>In the order of <see cref="ConsoleColor"/>, bright enough for the dark background.</summary>
    private static readonly ImmutableSolidColorBrush[] s_colors =
    [
        .. new[]
        {
            "#6B7280", "#60A5FA", "#4ADE80", "#2DD4BF", "#F87171", "#C084FC", "#FBBF24", "#CBD0D8",
            "#8B93A1", "#93C5FD", "#86EFAC", "#67E8F9", "#FCA5A5", "#D8B4FE", "#FDE68A", "#F7FAFC",
        }.Select(color => new ImmutableSolidColorBrush(Color.Parse(color))),
    ];

    private readonly StringBuilder _run = new();
    private TerminalCell[] _cells = [];
    private (int From, int To, int Cursor, bool IsFocused) _marks = (0, 0, NoCursor, false);

    public TerminalRow() => IsHitTestVisible = false;

    /// <param name="cells">The characters.</param>
    /// <param name="from">The first selected column.</param>
    /// <param name="to">The column behind the last selected one.</param>
    /// <param name="cursor">The column of the cursor, or <see cref="NoCursor"/>.</param>
    /// <param name="isFocused">Whether keys come here; the cursor shows it.</param>
    public void Show(ReadOnlySpan<TerminalCell> cells, int from, int to, int cursor, bool isFocused)
    {
        (int, int, int, bool) marks = (from, to, cursor, cursor != NoCursor && isFocused);
        if (marks == _marks && cells.SequenceEqual(_cells))
        {
            return;
        }

        if (_cells.Length != cells.Length)
        {
            _cells = new TerminalCell[cells.Length];
        }

        cells.CopyTo(_cells);
        _marks = marks;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_marks.To > _marks.From)
        {
            context.FillRectangle(s_selection, CellsAt(_marks.From, _marks.To - _marks.From));
        }

        // Neighbours with the same colour are drawn together.
        for (int start = 0; start < _cells.Length;)
        {
            int end = start;
            _run.Clear();
            while (end < _cells.Length && _cells[end].ColorNumber == _cells[start].ColorNumber)
            {
                _run.Append(_cells[end++].Character);
            }

            MonospaceText.Draw(context, s_colors[_cells[start].ColorNumber & 15], _run.ToString(), start * MonospaceText.CellWidth, 0);
            start = end;
        }

        if (_marks.Cursor == NoCursor)
        {
            return;
        }

        Rect cursor = CellsAt(_marks.Cursor, 1);
        if (_marks.IsFocused)
        {
            context.FillRectangle(s_cursor, cursor.WithWidth(2));
        }
        else
        {
            context.DrawRectangle(new ImmutablePen(s_cursor), cursor.Deflate(0.5));
        }
    }

    private static Rect CellsAt(int column, int count) =>
        new(column * MonospaceText.CellWidth, 0, count * MonospaceText.CellWidth, MonospaceText.CellHeight);
}
