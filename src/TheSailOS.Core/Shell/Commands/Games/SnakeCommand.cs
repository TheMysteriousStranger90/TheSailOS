using TheSailOS.Core.Games;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Shell.Commands.Games;

public sealed class SnakeCommand(HighScoreTable scores) : IShellCommand
{
    public string Name => "snake";

    public string Summary => "Snake: the arrows turn, Escape ends";

    public string Usage => "snake";

    public bool RequiresScreen => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ILineScreen screen = context.Screen;
        var game = new SnakeGame(30, 18, Random.Shared);
        var frame = new TextFrame(screen, (2 * game.Width) + 2, game.Height + 3);
        GameScreen.Play(
            screen,
            context.Terminal,
            () => TimeSpan.FromMilliseconds(Math.Max(60, 160 - game.Score)),
            key => Turn(game, key),
            game.Step,
            () => Draw(game, frame),
            () => game.IsOver);
        GameScreen.Finish(context, scores, "snake", game.Score, $"Snake: {game.Score} points");
        return ExitCode.Success;
    }

    private static void Turn(SnakeGame game, ConsoleKey key)
    {
        switch (key)
        {
            case ConsoleKey.UpArrow:
                game.Turn(Direction.Up);
                break;
            case ConsoleKey.DownArrow:
                game.Turn(Direction.Down);
                break;
            case ConsoleKey.LeftArrow:
                game.Turn(Direction.Left);
                break;
            case ConsoleKey.RightArrow:
                game.Turn(Direction.Right);
                break;
        }
    }

    /// <summary>A cell is two characters wide, because characters are twice as high as wide.</summary>
    private static void Draw(SnakeGame game, TextFrame frame)
    {
        frame.Clear();
        GameScreen.DrawBorder(frame, 2 * game.Width, game.Height);
        frame.Put(1 + (2 * game.Food.Column), 1 + game.Food.Row, "()", ConsoleColor.Red);
        foreach (Cell cell in game.Snake)
        {
            frame.Put(1 + (2 * cell.Column), 1 + cell.Row, cell == game.Head ? "@@" : "##", ConsoleColor.Green);
        }

        frame.Put(0, game.Height + 2, $"Score: {game.Score}   {(game.IsOver ? GameScreen.OverText : "")}", ConsoleColor.Cyan);
        frame.Show();
    }
}
