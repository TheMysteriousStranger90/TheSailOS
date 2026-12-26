using TheSailOS.Core.Games;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps.Games;

namespace TheSailOS.Desktop.Tests.Apps;

public sealed class GameViewModelTests : IDisposable
{
    private readonly LoggedInDesktop _anna = new("anna", TemporarySystem.AnnaPassword);

    public void Dispose() => _anna.Dispose();

    [Fact]
    public void Snake_RunsUntilTheWall_AndPausesInBetween()
    {
        SnakeViewModel snake = _anna.Open<SnakeViewModel>("snake");
        Cell head = snake.Game.Head;
        snake.Tick(TimeSpan.FromMilliseconds(50));
        Assert.Equal(head, snake.Game.Head);

        // However long a frame took, it is one step.
        snake.Tick(TimeSpan.FromSeconds(3));
        Assert.Equal(head with { Column = head.Column + 1 }, snake.Game.Head);

        snake.Pause();
        Assert.Equal("Paused", snake.Headline);
        snake.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal(head with { Column = head.Column + 1 }, snake.Game.Head);
        snake.Turn(Direction.Up);
        Assert.True(snake.IsRunning);
        for (int i = 0; i < 30; i++)
        {
            snake.Tick(TimeSpan.FromSeconds(1));
        }

        Assert.Equal("Game over", snake.Headline);
        Assert.False(snake.IsRunning);
        snake.StartNew();
        Assert.Null(snake.Headline);
    }

    [Fact]
    public void Tetris_Result_IsWrittenDownOnceAndShown()
    {
        TetrisViewModel tetris = _anna.Open<TetrisViewModel>("tetris");
        while (!tetris.IsOver)
        {
            tetris.Drop();
        }

        int points = tetris.Game.Score;
        LoggedInDesktop.WaitUntil(() => tetris.Best.Count == 1);
        Assert.Equal($"1.  {points}", tetris.Best[0]);
        Assert.Equal("Number 1 of your best results", tetris.PlaceText);
        tetris.StartNew();
        Assert.Equal("", tetris.PlaceText);
        _anna.Desktop.CloseActive();

        Assert.Equal(points, Assert.Single(_anna.Test.Context.Runtime.Scores.GetBest(_anna.Desktop.Session, "tetris")).Points);
    }

    [Fact]
    public void TicTacToe_WinsInARow_CountUntilOneIsLost()
    {
        TicTacToeViewModel game = _anna.Open<TicTacToeViewModel>("tictactoe");
        int wins = 0;
        int longest = 0;
        for (int i = 0; i < 60; i++)
        {
            while (!game.IsOver)
            {
                game.Play(FindField(game.Game));
            }

            wins = game.Game.Winner switch
            {
                TicTacToeGame.Player => wins + 1,
                TicTacToeGame.Computer => 0,
                _ => wins,
            };
            longest = Math.Max(longest, wins);
            Assert.Equal(wins.ToString(System.Globalization.CultureInfo.InvariantCulture), game.Facts[0].Value);
            game.StartNew();
        }

        Assert.True(longest > 1);
        game.Dispose();
        LoggedInDesktop.WaitUntil(() => _anna.Test.Context.Runtime.Scores.GetBest(_anna.Desktop.Session, "tictactoe-easy") is [var best, ..] && best.Points == longest);
    }

    [Fact]
    public void Mines_OtherLevel_HasAnotherFieldAndTable()
    {
        MineViewModel mines = _anna.Open<MineViewModel>("minesweeper");
        Assert.False(mines.IsRunning);
        mines.Open(new Cell(4, 4));
        Assert.True(mines.IsRunning);
        mines.Tick(TimeSpan.FromSeconds(65));
        Assert.Equal("1:05", mines.Facts[1].Value);
        foreach (int index in Enumerable.Range(0, 81))
        {
            var cell = new Cell(index % 9, index / 9);
            if (!mines.Game.HasMine(cell))
            {
                mines.Open(cell);
            }
        }

        Assert.Equal("You win!", mines.Headline);
        LoggedInDesktop.WaitUntil(() => mines.Best.Count == 1);
        Assert.Equal("1.  1:05", mines.Best[0]);

        mines.ChooseLevel(2);
        Assert.Equal(30, mines.Game.Level.Width);
        LoggedInDesktop.WaitUntil(() => mines.HasNoResults);
        mines.MoveCursor(100, 100);
        Assert.Equal(new Cell(29, 15), mines.Cursor);
    }

    [Fact]
    public void Doubling_Undo_TakesOneMoveBack()
    {
        DoublingViewModel game = _anna.Open<DoublingViewModel>("2048");
        int[] before = Board(game.Game);
        foreach (Direction direction in Enum.GetValues<Direction>())
        {
            if (!Board(game.Game).SequenceEqual(before))
            {
                break;
            }

            game.Move(direction);
        }

        game.Undo();
        Assert.Equal(before, Board(game.Game));
        game.Undo();
        Assert.Equal(before, Board(game.Game));
    }

    private static int[] Board(DoublingGame game) => [.. Enumerable.Range(0, 16).Select(index => game[index % 4, index / 4])];

    /// <summary>Wins if it can, prevents the loss if it must, and takes the middle otherwise.</summary>
    private static int FindField(TicTacToeGame game)
    {
        int[] free = [.. Enumerable.Range(0, 9).Where(field => game.Board[field] == ' ')];
        int[][] lines = [[0, 1, 2], [3, 4, 5], [6, 7, 8], [0, 3, 6], [1, 4, 7], [2, 5, 8], [0, 4, 8], [2, 4, 6]];
        foreach (char player in "XO")
        {
            foreach (int[] line in lines)
            {
                if (line.Count(field => game.Board[field] == player) == 2 && line.Where(free.Contains).ToArray() is [var wanted])
                {
                    return wanted;
                }
            }
        }

        return free.Contains(4) ? 4 : free[0];
    }
}
