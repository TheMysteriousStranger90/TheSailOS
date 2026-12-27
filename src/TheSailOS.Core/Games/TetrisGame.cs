namespace TheSailOS.Core.Games;

/// <summary>The rules of Tetris. Whoever shows the game calls <see cref="Fall"/> every <see cref="FallInterval"/>.</summary>
public sealed class TetrisGame
{
    public const int Width = 10;
    public const int Height = 20;

    private const int LinesPerLevel = 10;
    private static readonly int[] s_points = [0, 100, 300, 500, 800];

    /// <summary>Each piece as the cells of its first position, in a square of the given size.</summary>
    private static readonly (int Size, Cell[] Cells)[] s_pieces =
    [
        (4, [new(0, 1), new(1, 1), new(2, 1), new(3, 1)]),
        (2, [new(0, 0), new(1, 0), new(0, 1), new(1, 1)]),
        (3, [new(1, 0), new(0, 1), new(1, 1), new(2, 1)]),
        (3, [new(1, 0), new(2, 0), new(0, 1), new(1, 1)]),
        (3, [new(0, 0), new(1, 0), new(1, 1), new(2, 1)]),
        (3, [new(0, 0), new(0, 1), new(1, 1), new(2, 1)]),
        (3, [new(2, 0), new(0, 1), new(1, 1), new(2, 1)]),
    ];

    private readonly Random _random;
    private readonly int[,] _board = new int[Height, Width];
    private readonly Queue<int> _bag = new();
    private int _piece;
    private Cell[] _cells = [];
    private Cell _corner;

    public TetrisGame(Random random)
    {
        _random = random;
        NextPiece = TakeFromBag();
        PlaceNextPiece();
    }

    public int Score { get; private set; }

    public int Lines { get; private set; }

    public int Level => 1 + (Lines / LinesPerLevel);

    public bool IsOver { get; private set; }

    /// <summary>The number of the next piece, from 1.</summary>
    public int NextPiece { get; private set; }

    /// <summary>The cells of the falling piece.</summary>
    public IEnumerable<Cell> Falling => _cells.Select(cell => new Cell(_corner.Column + cell.Column, _corner.Row + cell.Row));

    public int FallingPiece => _piece;

    /// <summary>Where the falling piece would land.</summary>
    public IEnumerable<Cell> Shadow
    {
        get
        {
            int rows = 0;
            while (IsFree(_cells, _corner with { Row = _corner.Row + rows + 1 }))
            {
                rows++;
            }

            return [.. Falling.Select(cell => cell with { Row = cell.Row + rows })];
        }
    }

    /// <summary>The pieces fall faster on each level.</summary>
    public TimeSpan FallInterval => TimeSpan.FromMilliseconds(Math.Max(80, 700 - (60 * (Level - 1))));

    /// <summary>The cells of a piece in its first position.</summary>
    public static IReadOnlyList<Cell> GetShape(int piece) => s_pieces[piece - 1].Cells;

    /// <returns>The number of the piece that lies there, or 0.</returns>
    public int this[int column, int row] => _board[row, column];

    public bool Move(int columns) => TryPlace(_cells, _corner with { Column = _corner.Column + columns });

    /// <summary>Turns the piece to the right; next to a wall it moves aside if that helps.</summary>
    public bool Rotate()
    {
        int size = s_pieces[_piece - 1].Size;
        Cell[] turned = [.. _cells.Select(cell => new Cell(size - 1 - cell.Row, cell.Column))];
        return new[] { 0, -1, 1, -2, 2 }.Any(shift => TryPlace(turned, _corner with { Column = _corner.Column + shift }));
    }

    /// <summary>Moves the piece down by one row, or leaves it where it lies.</summary>
    /// <returns>False when it has landed.</returns>
    public bool Fall()
    {
        if (IsOver)
        {
            return false;
        }

        if (TryPlace(_cells, _corner with { Row = _corner.Row + 1 }))
        {
            return true;
        }

        Land();
        return false;
    }

    /// <summary>Lets the piece fall all the way. Each row gives two points.</summary>
    public void Drop()
    {
        while (Fall())
        {
            Score += 2;
        }
    }

    private bool TryPlace(Cell[] cells, Cell corner)
    {
        bool isFree = !IsOver && IsFree(cells, corner);
        if (isFree)
        {
            _cells = cells;
            _corner = corner;
        }

        return isFree;
    }

    private bool IsFree(Cell[] cells, Cell corner) => cells.All(cell =>
    {
        int column = corner.Column + cell.Column;
        int row = corner.Row + cell.Row;
        return column is >= 0 and < Width && row is >= 0 and < Height && _board[row, column] == 0;
    });

    private void Land()
    {
        foreach (Cell cell in Falling)
        {
            _board[cell.Row, cell.Column] = _piece;
        }

        int removed = RemoveFullRows();
        Score += s_points[removed] * Level;
        Lines += removed;
        PlaceNextPiece();
    }

    private int RemoveFullRows()
    {
        int target = Height - 1;
        for (int row = Height - 1; row >= 0; row--)
        {
            if (Enumerable.Range(0, Width).All(column => _board[row, column] != 0))
            {
                continue;
            }

            for (int column = 0; column < Width; column++)
            {
                _board[target, column] = _board[row, column];
            }

            target--;
        }

        for (int row = target; row >= 0; row--)
        {
            for (int column = 0; column < Width; column++)
            {
                _board[row, column] = 0;
            }
        }

        return target + 1;
    }

    private void PlaceNextPiece()
    {
        _piece = NextPiece;
        NextPiece = TakeFromBag();
        (int size, Cell[] cells) = s_pieces[_piece - 1];
        IsOver = !TryPlace(cells, new Cell((Width - size) / 2, 0));
    }

    /// <summary>All seven pieces come once before one comes again, so nobody waits forever for a long one.</summary>
    private int TakeFromBag()
    {
        if (_bag.Count == 0)
        {
            int[] pieces = [.. Enumerable.Range(1, s_pieces.Length)];
            _random.Shuffle(pieces);
            foreach (int piece in pieces)
            {
                _bag.Enqueue(piece);
            }
        }

        return _bag.Dequeue();
    }
}
