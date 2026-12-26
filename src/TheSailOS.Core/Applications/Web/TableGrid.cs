using System.Globalization;

namespace TheSailOS.Core.Applications.Web;

/// <summary>Finds the row and the column of each cell of a table.</summary>
internal sealed class TableGrid
{
    private const int MaximumColumns = 60;

    public List<TableRow> Rows { get; } = [];

    public int ColumnCount { get; private set; }

    public static TableGrid Create(HtmlNode table)
    {
        var grid = new TableGrid();
        HtmlNode[] rows = [.. FindRows(table)];

        // For each column the last row in which a cell from above still covers it.
        int[] covered = new int[MaximumColumns];
        Array.Fill(covered, -1);
        for (int row = 0; row < rows.Length; row++)
        {
            var cells = new List<TableCell>();
            int column = 0;
            foreach (HtmlNode cell in rows[row].Children.Where(static child => child.Style is { Display: PageDisplay.TableCell }))
            {
                while (column < MaximumColumns && covered[column] >= row)
                {
                    column++;
                }

                if (column >= MaximumColumns)
                {
                    break;
                }

                int columns = Math.Min(ReadCount(cell["colspan"]), MaximumColumns - column);
                int lastRow = Math.Min(rows.Length, row + ReadCount(cell["rowspan"])) - 1;
                cells.Add(new TableCell(cell, column, columns, lastRow));
                covered.AsSpan(column, columns).Fill(lastRow);
                column += columns;
                grid.ColumnCount = Math.Max(grid.ColumnCount, column);
            }

            grid.Rows.Add(new TableRow(rows[row], cells));
        }

        return grid;
    }

    private static int ReadCount(string? text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int count) && count > 0 ? count : 1;

    private static IEnumerable<HtmlNode> FindRows(HtmlNode parent)
    {
        foreach (HtmlNode child in parent.Children)
        {
            if (child.Style is { Display: PageDisplay.TableRow })
            {
                yield return child;
            }
            else if (child.Style is { Display: PageDisplay.TableGroup })
            {
                foreach (HtmlNode row in FindRows(child))
                {
                    yield return row;
                }
            }
        }
    }
}
