using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Kernel;

/// <summary>
/// The console as the shell sees it. All keys go through this class, so that Ctrl+C is noticed while a command
/// runs and keys typed meanwhile are kept for the next line.
/// </summary>
internal sealed class ConsoleScreen : ILineScreen
{
    private static readonly TimeSpan s_pollInterval = TimeSpan.FromMilliseconds(10);

    private readonly Queue<ConsoleKeyInfo> _typedAhead = new();

    public int Width => Console.WindowWidth;

    public int Height => Console.WindowHeight;

    public int CursorLeft => Console.CursorLeft;

    public int CursorTop => Console.CursorTop;

    public ConsoleKeyInfo ReadKey()
    {
        if (_typedAhead.TryDequeue(out ConsoleKeyInfo key))
        {
            return key;
        }

        // Sleeping leaves the processor to background jobs.
        while (!Console.KeyAvailable)
        {
            Thread.Sleep(s_pollInterval);
        }

        return Console.ReadKey(intercept: true);
    }

    /// <summary>Whether Ctrl+C was pressed since the last call. It also discards what was typed before it.</summary>
    public bool TakeInterrupt()
    {
        bool isInterrupted = false;
        while (Console.KeyAvailable)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control))
            {
                _typedAhead.Clear();
                isInterrupted = true;
            }
            else
            {
                _typedAhead.Enqueue(key);
            }
        }

        return isInterrupted;
    }

    public void Write(string text)
    {
        Console.ForegroundColor = ConsoleColor.White;
        Console.Write(text);
    }

    public static void WritePrompt(string text)
    {
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.Write(text);
        Console.ForegroundColor = ConsoleColor.White;
    }

    public void SetCursor(int left, int top) => Console.SetCursorPosition(left, top);

    public void Clear() => Console.Clear();
}
