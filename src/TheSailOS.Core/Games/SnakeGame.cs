namespace TheSailOS.Core.Games;

/// <summary>The rules of Snake. Whoever shows the game calls <see cref="Step"/> at a steady pace.</summary>
public sealed class SnakeGame
{
    private const int PointsPerFood = 10;

    private readonly Random _random;
    private readonly LinkedList<Cell> _snake = new();
    private readonly HashSet<Cell> _occupied = [];
    private Direction _lastStep = Direction.Right;
    private Direction _direction = Direction.Right;

    public SnakeGame(int width, int height, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 5);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 5);

        Width = width;
        Height = height;
        _random = random;
        for (int i = 2; i >= 0; i--)
        {
            Extend(new Cell((width / 2) - i, height / 2));
        }

        PlaceFood();
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>From the head to the tail.</summary>
    public IReadOnlyCollection<Cell> Snake => _snake;

    public Cell Head => _snake.First!.Value;

    public Cell Food { get; private set; }

    public int Score { get; private set; }

    public bool IsOver { get; private set; }

    /// <summary>The next step goes this way. Turning back into the own neck is ignored.</summary>
    public void Turn(Direction direction)
    {
        bool isReverse = (direction, _lastStep) is (Direction.Up, Direction.Down) or (Direction.Down, Direction.Up)
            or (Direction.Left, Direction.Right) or (Direction.Right, Direction.Left);
        if (!isReverse)
        {
            _direction = direction;
        }
    }

    public void Step()
    {
        if (IsOver)
        {
            return;
        }

        _lastStep = _direction;
        Cell next = _direction switch
        {
            Direction.Up => Head with { Row = Head.Row - 1 },
            Direction.Down => Head with { Row = Head.Row + 1 },
            Direction.Left => Head with { Column = Head.Column - 1 },
            _ => Head with { Column = Head.Column + 1 },
        };

        bool isEating = next == Food;
        if (!isEating)
        {
            // The tail moves away first, so the head may take its place.
            _occupied.Remove(_snake.Last!.Value);
            _snake.RemoveLast();
        }

        if (next.Column < 0 || next.Column >= Width || next.Row < 0 || next.Row >= Height || _occupied.Contains(next))
        {
            IsOver = true;
            return;
        }

        Extend(next);
        if (isEating)
        {
            Score += PointsPerFood;
            PlaceFood();
        }
    }

    private void Extend(Cell head)
    {
        _snake.AddFirst(head);
        _occupied.Add(head);
    }

    private void PlaceFood()
    {
        int free = (Width * Height) - _occupied.Count;
        if (free == 0)
        {
            // The snake fills the board: nobody can play better.
            IsOver = true;
            return;
        }

        int index = _random.Next(free);
        for (int i = 0; ; i++)
        {
            var cell = new Cell(i % Width, i / Width);
            if (!_occupied.Contains(cell) && index-- == 0)
            {
                Food = cell;
                return;
            }
        }
    }
}
