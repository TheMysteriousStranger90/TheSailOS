namespace TheSailOS.Core.Applications.Sheets;

/// <summary>A rectangle of cells, both corners included.</summary>
public readonly record struct CellRange
{
    public CellRange(CellAddress one, CellAddress other)
    {
        First = new CellAddress(Math.Min(one.Column, other.Column), Math.Min(one.Row, other.Row));
        Last = new CellAddress(Math.Max(one.Column, other.Column), Math.Max(one.Row, other.Row));
    }

    public CellAddress First { get; }

    public CellAddress Last { get; }

    public int Count => (Last.Column - First.Column + 1) * (Last.Row - First.Row + 1);

    /// <summary>Row by row.</summary>
    public IEnumerable<CellAddress> Cells
    {
        get
        {
            for (int row = First.Row; row <= Last.Row; row++)
            {
                for (int column = First.Column; column <= Last.Column; column++)
                {
                    yield return new CellAddress(column, row);
                }
            }
        }
    }

    public bool Contains(CellAddress cell) =>
        cell.Column >= First.Column && cell.Column <= Last.Column && cell.Row >= First.Row && cell.Row <= Last.Row;

    public override string ToString() => First == Last ? First.ToString() : $"{First}:{Last}";
}
