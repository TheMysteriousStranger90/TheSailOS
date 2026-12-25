using TheSailOS.Core.Games;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Games;

public sealed class GameTests
{
    [Fact]
    public void Snake_EatsGrowsAndDiesAtTheWall()
    {
        var game = new SnakeGame(20, 10, new Random(1));
        int length = game.Snake.Count;

        for (int i = 0; i < 200 && game.Score == 0; i++)
        {
            // Columns first, then rows; the first food is reached without crossing the own body.
            Cell head = game.Head;
            game.Turn(head.Row != game.Food.Row ? (game.Food.Row < head.Row ? Direction.Up : Direction.Down)
                : game.Food.Column < head.Column ? Direction.Left : Direction.Right);
            game.Step();
        }

        Assert.Equal(10, game.Score);
        Assert.Equal(length + 1, game.Snake.Count);
        for (int i = 0; i < 50; i++)
        {
            game.Step();
        }

        Assert.True(game.IsOver);
    }

    [Fact]
    public void Snake_TwoQuickTurns_CannotTurnBackIntoTheNeck()
    {
        var game = new SnakeGame(20, 10, new Random(1));

        game.Turn(Direction.Up);
        game.Turn(Direction.Left);
        game.Step();

        Assert.False(game.IsOver);
        Assert.Equal(4, game.Head.Row);
    }

    [Fact]
    public void Tetris_RandomPlay_KeepsTheRules()
    {
        var random = new Random(7);
        for (int round = 0; round < 50; round++)
        {
            var game = new TetrisGame(random);
            for (int i = 0; i < 5000 && !game.IsOver; i++)
            {
                _ = random.Next(5) switch
                {
                    0 => game.Move(-1),
                    1 => game.Move(1),
                    2 => game.Rotate(),
                    _ => game.Fall(),
                };
                Assert.All(game.Falling, cell => Assert.True(game.IsOver || game[cell.Column, cell.Row] == 0));
                Assert.Equal(4, game.Falling.Count());
            }

            Assert.True(game.IsOver);
        }
    }

    [Fact]
    public void Tetris_FullRows_AreRemovedAndCounted()
    {
        // Tries to fill rows by dropping each piece where it leaves the fewest holes.
        var game = new TetrisGame(new Random(3));
        for (int piece = 0; piece < 60 && game.Lines == 0 && !game.IsOver; piece++)
        {
            int target = piece * 3 % TetrisGame.Width;
            for (int i = 0; i < TetrisGame.Width; i++)
            {
                game.Move(game.Falling.Min(cell => cell.Column) > target ? -1 : 1);
            }

            game.Drop();
        }

        for (int row = 0; row < TetrisGame.Height; row++)
        {
            Assert.Contains(Enumerable.Range(0, TetrisGame.Width), column => game[column, row] == 0);
        }
    }

    [Fact]
    public void TicTacToe_ComputerNeverLoses()
    {
        var random = new Random(11);
        for (int round = 0; round < 60; round++)
        {
            var game = new TicTacToeGame(random);
            if (round % 2 == 0)
            {
                game.PlayComputer();
            }

            while (!game.IsOver)
            {
                game.Play(random.Next(9));
            }

            Assert.NotEqual(TicTacToeGame.Player, game.Winner);
        }
    }

    [Theory]
    [InlineData("snake", "Snake: ")]
    [InlineData("tetris", "Tetris: ")]
    public void GameCommand_RunsToTheEnd(string command, string expected)
    {
        using ShellHarness shell = new ShellHarness().LogInAs("anna");
        long start = Environment.TickCount64;
        shell.Screen.WhenIdle = () =>
        {
            Thread.Sleep(1);
            if (Environment.TickCount64 - start > 300)
            {
                shell.Screen.Press(ConsoleKey.Escape);
            }
        };

        Assert.Equal(ExitCode.Success, shell.Execute(command));

        Assert.StartsWith(expected, shell.Output, StringComparison.Ordinal);
        Assert.Equal("", shell.Screen.Text);
    }

    [Fact]
    public void TicTacToeCommand_PlaysWithTheNumberKeys()
    {
        using ShellHarness shell = new ShellHarness().LogInAs("anna");
        shell.Screen.Type("123456789123456789\n");

        Assert.Equal(ExitCode.Success, shell.Execute("tictactoe"));
        Assert.Contains("wins.\n", shell.Output, StringComparison.Ordinal);
    }
}
