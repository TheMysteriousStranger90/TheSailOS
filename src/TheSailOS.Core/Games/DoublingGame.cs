namespace TheSailOS.Core.Games;

/// <summary>The rules of 2048: all tiles slide to one side, and two equal ones become one of twice the value.</summary>
public sealed class DoublingGame
{
    public const int Size = 4;
    public const int Goal = 2048;

    private readonly Random _random;
    private int[] _tiles = new int[Size * Size];
    private (int[] Tiles, int Score)? _before;

    public DoublingGame(Random random)
    {
        _random = random;
        AddTile();
        AddTile();
    }

    /// <param name="random">Chooses where new tiles appear.</param>
    /// <param name="tiles">The board, row by row, 0 for an empty field.</param>
    internal DoublingGame(Random random, int[] tiles)
    {
        _random = random;
        _tiles = tiles;
    }

    public int Score { get; private set; }

    /// <summary>The field of the tile that came last, or -1.</summary>
    public int LastAdded { get; private set; } = -1;

    public int Highest => _tiles.Max();

    public bool CanUndo => _before is not null;

    /// <summary>Whether nothing can move any more.</summary>
    public bool IsOver => !_tiles.Contains(0) && !Enum.GetValues<Direction>().Any(direction => Slide(direction, out _).AsSpan().SequenceEqual(_tiles) is false);

    public int this[int column, int row] => _tiles[(row * Size) + column];

    /// <returns>False if nothing has moved; then no new tile comes either.</returns>
    public bool Move(Direction direction)
    {
        int[] moved = Slide(direction, out int points);
        if (moved.AsSpan().SequenceEqual(_tiles))
        {
            return false;
        }

        _before = (_tiles, Score);
        _tiles = moved;
        Score += points;
        AddTile();
        return true;
    }

    /// <summary>Takes back the last move. Only one, otherwise it would be no game.</summary>
    public void Undo()
    {
        if (_before is { } before)
        {
            (_tiles, Score) = before;
            _before = null;
            LastAdded = -1;
        }
    }

    private int[] Slide(Direction direction, out int points)
    {
        int[] result = new int[_tiles.Length];
        points = 0;
        for (int line = 0; line < Size; line++)
        {
            int target = 0;
            int waiting = 0;
            for (int i = 0; i < Size; i++)
            {
                int tile = _tiles[IndexOf(line, i)];
                if (tile == 0)
                {
                    continue;
                }

                if (tile == waiting)
                {
                    // A tile that was just made does not double again in the same move.
                    result[IndexOf(line, target - 1)] = 2 * tile;
                    points += 2 * tile;
                    waiting = 0;
                }
                else
                {
                    result[IndexOf(line, target++)] = tile;
                    waiting = tile;
                }
            }
        }

        return result;

        // Counted from the side to which everything slides.
        int IndexOf(int line, int position) => direction switch
        {
            Direction.Left => (line * Size) + position,
            Direction.Right => (line * Size) + Size - 1 - position,
            Direction.Up => (position * Size) + line,
            _ => ((Size - 1 - position) * Size) + line,
        };
    }

    private void AddTile()
    {
        int[] free = [.. Enumerable.Range(0, _tiles.Length).Where(field => _tiles[field] == 0)];
        LastAdded = free[_random.Next(free.Length)];
        _tiles[LastAdded] = _random.Next(10) == 0 ? 4 : 2;
    }
}
