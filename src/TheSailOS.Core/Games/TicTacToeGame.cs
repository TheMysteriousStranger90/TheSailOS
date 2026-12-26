namespace TheSailOS.Core.Games;

/// <summary>The rules of Tic-Tac-Toe, and a computer that never loses unless it is told to be careless.</summary>
public sealed class TicTacToeGame
{
    public const char Player = 'X';
    public const char Computer = 'O';
    private const char Empty = ' ';

    private static readonly int[][] s_lines = [[0, 1, 2], [3, 4, 5], [6, 7, 8], [0, 3, 6], [1, 4, 7], [2, 5, 8], [0, 4, 8], [2, 4, 6]];

    private readonly Random _random;
    private readonly char[] _board = [.. Enumerable.Repeat(Empty, 9)];

    private readonly double _carelessness;

    /// <param name="random">Chooses between fields of the same worth.</param>
    /// <param name="carelessness">How often the computer sets just anywhere, from 0 to 1.</param>
    public TicTacToeGame(Random random, double carelessness = 0)
    {
        _random = random;
        _carelessness = carelessness;
    }

    /// <summary>The nine fields, row by row.</summary>
    public IReadOnlyList<char> Board => _board;

    /// <summary>The three fields that have won, or nothing.</summary>
    public IReadOnlyList<int> WinningLine => Array.Find(s_lines, line => _board[line[0]] != Empty && line.All(place => _board[place] == _board[line[0]])) ?? [];

    /// <summary>X, O, or <see langword="null"/>.</summary>
    public char? Winner => FindWinner();

    public bool IsOver => Winner is not null || !_board.Contains(Empty);

    /// <summary>Sets an X and lets the computer answer.</summary>
    /// <returns>False if the field is taken.</returns>
    public bool Play(int field)
    {
        if (IsOver || field is < 0 or > 8 || _board[field] != Empty)
        {
            return false;
        }

        _board[field] = Player;
        PlayComputer();
        return true;
    }

    /// <summary>Lets the computer set an O. Called directly, it begins the game.</summary>
    public void PlayComputer()
    {
        if (IsOver)
        {
            return;
        }

        if (_random.NextDouble() < _carelessness)
        {
            int[] free = FreeFields();
            _board[free[_random.Next(free.Length)]] = Computer;
            return;
        }

        // Of several equally good fields any one, so that games differ.
        var best = new List<int>();
        int bestValue = int.MinValue;
        foreach (int field in FreeFields())
        {
            _board[field] = Computer;
            int value = -Evaluate(Player);
            _board[field] = Empty;
            if (value > bestValue)
            {
                best.Clear();
                bestValue = value;
            }

            if (value == bestValue)
            {
                best.Add(field);
            }
        }

        _board[best[_random.Next(best.Count)]] = Computer;
    }

    /// <summary>How good the position is for the one whose turn it is: 1 wins, 0 draws, -1 loses.</summary>
    private int Evaluate(char turn)
    {
        if (FindWinner() is { } winner)
        {
            return winner == turn ? 1 : -1;
        }

        int best = int.MinValue;
        foreach (int field in FreeFields())
        {
            _board[field] = turn;
            best = Math.Max(best, -Evaluate(turn == Player ? Computer : Player));
            _board[field] = Empty;
        }

        return best == int.MinValue ? 0 : best;
    }

    private int[] FreeFields() => [.. Enumerable.Range(0, _board.Length).Where(field => _board[field] == Empty)];

    private char? FindWinner()
    {
        foreach (int[] line in s_lines)
        {
            char first = _board[line[0]];
            if (first != Empty && first == _board[line[1]] && first == _board[line[2]])
            {
                return first;
            }
        }

        return null;
    }
}
