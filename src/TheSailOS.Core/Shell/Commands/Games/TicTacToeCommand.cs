using TheSailOS.Core.Games;
using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Shell.Commands.Games;

public sealed class TicTacToeCommand : IShellCommand
{
    /// <summary>The number keys lie like the fields: 7 is the top left one.</summary>
    private static readonly int[] s_fieldOfDigit = [6, 7, 8, 3, 4, 5, 0, 1, 2];

    public string Name => "tictactoe";

    public string Summary => "Tic-Tac-Toe against the computer with the keys 1 to 9";

    public string Usage => "tictactoe";

    public bool RequiresScreen => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ILineScreen screen = context.Screen;
        var game = new TicTacToeGame(Random.Shared);
        var frame = new TextFrame(screen, 60, 12);
        try
        {
            while (!game.IsOver)
            {
                Draw(game, frame, "Your turn: 1 to 9, laid out as on the number pad. Escape ends.");
                ConsoleKeyInfo key = screen.ReadKey();
                if (key.Key == ConsoleKey.Escape || (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control)))
                {
                    return ExitCode.Success;
                }

                if (key.KeyChar is >= '1' and <= '9')
                {
                    game.Play(s_fieldOfDigit[key.KeyChar - '1']);
                }
            }

            Draw(game, frame, $"{Describe(game)} Press Enter.");
            GameScreen.WaitForEnter(screen);
        }
        finally
        {
            screen.Clear();
        }

        context.Output.WriteLine(Describe(game));
        return ExitCode.Success;
    }

    private static string Describe(TicTacToeGame game) => game.Winner switch
    {
        TicTacToeGame.Player => "You win.",
        TicTacToeGame.Computer => "The computer wins.",
        _ => "Nobody wins.",
    };

    private static void Draw(TicTacToeGame game, TextFrame frame, string message)
    {
        frame.Clear();
        for (int field = 0; field < 9; field++)
        {
            int column = 2 + (4 * (field % 3));
            int row = 1 + (2 * (field / 3));
            char mark = game.Board[field];
            frame.Put(column, row, mark.ToString(), mark == TicTacToeGame.Player ? ConsoleColor.Green : ConsoleColor.Red);
            if (field % 3 < 2)
            {
                frame.Put(column + 2, row, "|", ConsoleColor.DarkGray);
            }

            if (field is 0 or 3)
            {
                frame.Put(1, row + 1, "---+---+---", ConsoleColor.DarkGray);
            }
        }

        frame.Put(0, 8, message, ConsoleColor.Cyan);
        frame.Show();
    }
}
