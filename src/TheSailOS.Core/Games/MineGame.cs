namespace TheSailOS.Core.Games;

/// <summary>The rules of Minesweeper. The first field is never a mine, and neither are those around it.</summary>
public sealed class MineGame(MineLevel level, Random random)
{
    private readonly bool[] _mines = new bool[level.Width * level.Height];
    private readonly bool[] _open = new bool[level.Width * level.Height];
    private readonly bool[] _flags = new bool[level.Width * level.Height];

    public MineLevel Level => level;

    /// <summary>Whether the first field was opened. Before that nobody knows where the mines are, not even the game.</summary>
    public bool IsStarted { get; private set; }

    /// <summary>The mine that ended the game, or <see langword="null"/>.</summary>
    public Cell? Exploded { get; private set; }

    public bool IsWon { get; private set; }

    public bool IsOver => IsWon || Exploded is not null;

    /// <summary>The mines that have no flag yet. With too many flags it is less than 0.</summary>
    public int MinesLeft => level.Mines - _flags.Count(flag => flag);

    public bool IsOpen(Cell cell) => _open[IndexOf(cell)];

    public bool HasFlag(Cell cell) => _flags[IndexOf(cell)];

    public bool HasMine(Cell cell) => _mines[IndexOf(cell)];

    /// <summary>How many of the eight fields around have a mine.</summary>
    public int CountMines(Cell cell) => Around(cell).Count(HasMine);

    public void ToggleFlag(Cell cell)
    {
        if (!IsOver && Contains(cell) && !IsOpen(cell))
        {
            _flags[IndexOf(cell)] ^= true;
        }
    }

    /// <summary>
    /// Opens a field. An open one with as many flags around it as mines opens all others around it, which is quick but
    /// dangerous if a flag is wrong.
    /// </summary>
    public void Open(Cell cell)
    {
        if (IsOver || !Contains(cell) || HasFlag(cell))
        {
            return;
        }

        if (!IsStarted)
        {
            PlaceMines(cell);
            IsStarted = true;
        }

        if (!IsOpen(cell))
        {
            Reveal(cell);
        }
        else if (Around(cell).Count(HasFlag) == CountMines(cell))
        {
            foreach (Cell neighbour in Around(cell).Where(neighbour => !HasFlag(neighbour)))
            {
                Reveal(neighbour);
            }
        }

        if (Exploded is null && _open.Count(open => open) == _open.Length - level.Mines)
        {
            IsWon = true;
            _mines.CopyTo(_flags, 0);
        }
    }

    private bool Contains(Cell cell) => cell.Column >= 0 && cell.Column < level.Width && cell.Row >= 0 && cell.Row < level.Height;

    private int IndexOf(Cell cell) => (cell.Row * level.Width) + cell.Column;

    private IEnumerable<Cell> Around(Cell cell)
    {
        for (int row = cell.Row - 1; row <= cell.Row + 1; row++)
        {
            for (int column = cell.Column - 1; column <= cell.Column + 1; column++)
            {
                var neighbour = new Cell(column, row);
                if (neighbour != cell && Contains(neighbour))
                {
                    yield return neighbour;
                }
            }
        }
    }

    private void PlaceMines(Cell first)
    {
        int[] possible =
        [
            .. Enumerable.Range(0, _mines.Length)
                .Where(index => Math.Abs((index % level.Width) - first.Column) > 1 || Math.Abs((index / level.Width) - first.Row) > 1),
        ];
        random.Shuffle(possible);
        foreach (int index in possible.Take(level.Mines))
        {
            _mines[index] = true;
        }
    }

    /// <summary>Fields without a mine around them open their neighbours too. Without recursion: a field has up to 480.</summary>
    private void Reveal(Cell start)
    {
        if (HasMine(start))
        {
            Exploded ??= start;
            return;
        }

        var waiting = new Stack<Cell>([start]);
        while (waiting.TryPop(out Cell cell))
        {
            if (IsOpen(cell) || HasFlag(cell))
            {
                continue;
            }

            _open[IndexOf(cell)] = true;
            if (CountMines(cell) == 0)
            {
                foreach (Cell neighbour in Around(cell))
                {
                    waiting.Push(neighbour);
                }
            }
        }
    }
}
