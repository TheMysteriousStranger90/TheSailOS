using System.Diagnostics;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Shell.Commands.Games;

/// <summary>What the games on the console have in common.</summary>
internal static class GameScreen
{
    public const string OverText = "Game over - press Enter";

    /// <summary>Runs a game that goes on by itself, until it is over or the player presses Escape.</summary>
    public static void Play(
        ILineScreen screen, ShellTerminal terminal, Func<TimeSpan> getInterval, Action<ConsoleKey> press, Action step, Action draw, Func<bool> isOver)
    {
        screen.SetCursorVisible(false);
        try
        {
            draw();
            long lastStep = Stopwatch.GetTimestamp();
            while (!isOver())
            {
                TimeSpan remaining = getInterval() - Stopwatch.GetElapsedTime(lastStep);
                if (remaining > TimeSpan.Zero && screen.WaitForKey(remaining))
                {
                    ConsoleKeyInfo key = screen.ReadKey();
                    if (key.Key == ConsoleKey.Escape || (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control)))
                    {
                        return;
                    }

                    press(key.Key);
                }
                else
                {
                    step();
                    lastStep = Stopwatch.GetTimestamp();
                }

                draw();
            }

            WaitForEnter(screen);
        }
        finally
        {
            screen.Clear();
            screen.SetCursorVisible(true);
        }

        terminal.ThrowIfInterrupted();
    }

    /// <summary>Writes the result down and tells whether it was one of the best.</summary>
    public static void Finish(CommandContext context, HighScoreTable scores, string game, int points, string result)
    {
        context.Output.WriteLine(result);
        if (scores.Add(context.Session, game, points) is { } place)
        {
            context.Output.WriteLine(place == 1 ? "This is your best result." : $"This is number {place} of your best results.");
        }
    }

    public static void WaitForEnter(ILineScreen screen)
    {
        while (screen.ReadKey().Key is not (ConsoleKey.Enter or ConsoleKey.Escape))
        {
        }
    }

    public static void DrawBorder(TextFrame frame, int width, int height)
    {
        string edge = "+" + new string('-', width) + "+";
        frame.Put(0, 0, edge, ConsoleColor.DarkGray);
        frame.Put(0, height + 1, edge, ConsoleColor.DarkGray);
        for (int row = 1; row <= height; row++)
        {
            frame.Put(0, row, "|", ConsoleColor.DarkGray);
            frame.Put(width + 1, row, "|", ConsoleColor.DarkGray);
        }
    }
}
