using TheSailOS.Core.Games;

namespace TheSailOS.Core.Tests.Games;

public sealed class NewGameTests
{
    [Theory]
    [InlineData(Direction.Left, new[] { 2, 2, 4, 0 }, new[] { 4, 4, 0, 0 }, 4)]
    [InlineData(Direction.Left, new[] { 2, 2, 2, 2 }, new[] { 4, 4, 0, 0 }, 8)]
    [InlineData(Direction.Right, new[] { 2, 2, 2, 0 }, new[] { 0, 0, 2, 4 }, 4)]
    [InlineData(Direction.Left, new[] { 4, 0, 0, 4 }, new[] { 8, 0, 0, 0 }, 8)]
    [InlineData(Direction.Right, new[] { 8, 4, 2, 0 }, new[] { 0, 8, 4, 2 }, 0)]
    public void DoublingMove_OneRow_SlidesAndDoubles(Direction direction, int[] row, int[] expected, int points)
    {
        var game = new DoublingGame(new Random(1), [.. row, .. new int[12]]);

        Assert.True(game.Move(direction));

        int added = game.LastAdded;
        Assert.Equal(expected, Enumerable.Range(0, 4).Select(column => column == added ? 0 : game[column, 0]));
        Assert.Equal(points, game.Score);
    }

    [Fact]
    public void DoublingMove_UpAndDown_MoveColumns()
    {
        var game = new DoublingGame(new Random(1), [2, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0]);

        game.Move(Direction.Up);
        Assert.Equal((4, 4), (game[0, 0], game[0, 1]));
        game.Undo();
        game.Move(Direction.Down);
        Assert.Equal((4, 4), (game[0, 3], game[0, 2]));
        Assert.Equal(4, game.Score);
    }

    [Fact]
    public void Doubling_NothingMoves_IsNoMoveAndMayBeTheEnd()
    {
        var full = new DoublingGame(new Random(1), [2, 4, 2, 4, 4, 2, 4, 2, 2, 4, 2, 4, 4, 2, 4, 2]);
        Assert.True(full.IsOver);
        Assert.False(full.Move(Direction.Left));

        var almost = new DoublingGame(new Random(1), [2, 4, 2, 4, 4, 2, 4, 2, 2, 4, 2, 4, 4, 2, 4, 4]);
        Assert.False(almost.IsOver);
        Assert.False(almost.Move(Direction.Up) && almost.Move(Direction.Left) && almost.Score == 0);
    }

    [Fact]
    public void Mines_FirstField_IsAlwaysSafeAndOpensMore()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            var game = new MineGame(MineLevel.All[2], new Random(seed));

            game.Open(new Cell(0, 0));

            Assert.Null(game.Exploded);
            Assert.True(game.IsOpen(new Cell(1, 1)));
            Assert.Equal(99, Cells(game).Count(game.HasMine));
        }
    }

    [Fact]
    public void Mines_AllOthersOpened_IsWon()
    {
        var game = new MineGame(MineLevel.All[0], new Random(3));
        game.Open(new Cell(4, 4));
        foreach (Cell cell in Cells(game).Where(cell => !game.HasMine(cell)))
        {
            Assert.False(game.IsOver && !game.IsWon);
            game.Open(cell);
        }

        Assert.True(game.IsWon);
        Assert.Equal(0, game.MinesLeft);
        Assert.All(Cells(game).Where(game.HasMine), cell => Assert.True(game.HasFlag(cell)));
    }

    [Fact]
    public void Mines_FlagsProtectAndHelp()
    {
        var game = new MineGame(MineLevel.All[0], new Random(3));
        game.Open(new Cell(4, 4));
        Cell mine = Cells(game).First(game.HasMine);
        game.ToggleFlag(mine);
        game.Open(mine);
        Assert.False(game.IsOver);

        // All mines have flags: a click on an open field opens the rest around it.
        foreach (Cell cell in Cells(game).Where(cell => game.HasMine(cell) && cell != mine))
        {
            game.ToggleFlag(cell);
        }

        for (int round = 0; round < 81 && !game.IsWon; round++)
        {
            foreach (Cell cell in Cells(game).Where(cell => game.IsOpen(cell) && game.CountMines(cell) > 0).ToArray())
            {
                game.Open(cell);
            }
        }

        Assert.Null(game.Exploded);
        Assert.True(Cells(game).Count(game.IsOpen) > 40);
    }

    [Fact]
    public void Mines_MineOpened_EndsTheGame()
    {
        var game = new MineGame(MineLevel.All[1], new Random(5));
        game.Open(new Cell(8, 8));
        Cell mine = Cells(game).First(game.HasMine);

        game.Open(mine);

        Assert.True(game.IsOver);
        Assert.False(game.IsWon);
        Assert.Equal(mine, game.Exploded);
    }

    [Fact]
    public void TetrisShadow_LiesWhereThePieceLands()
    {
        var game = new TetrisGame(new Random(2));
        Cell[] shadow = [.. game.Shadow];
        int piece = game.FallingPiece;

        game.Drop();

        Assert.All(shadow, cell => Assert.Equal(piece, game[cell.Column, cell.Row]));
    }

    [Fact]
    public void TicTacToe_CarelessComputer_CanBeBeaten()
    {
        int wins = 0;
        for (int seed = 0; seed < 50; seed++)
        {
            var game = new TicTacToeGame(new Random(seed), carelessness: 1);
            foreach (int field in new[] { 4, 0, 8, 2, 6, 1, 3, 5, 7 })
            {
                game.Play(field);
            }

            wins += game.Winner == TicTacToeGame.Player ? 1 : 0;
            Assert.Equal(game.Winner is null ? 0 : 3, game.WinningLine.Count);
        }

        Assert.True(wins > 10);
    }

    private static IEnumerable<Cell> Cells(MineGame game) =>
        Enumerable.Range(0, game.Level.Width * game.Level.Height).Select(index => new Cell(index % game.Level.Width, index / game.Level.Width));
}
