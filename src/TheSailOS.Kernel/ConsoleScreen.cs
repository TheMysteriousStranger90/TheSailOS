using Cosmos.Kernel.System.Sessions;
using TheSailOS.Core.Consoles;
using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Kernel;

/// <summary>
/// The console as the shell sees it. All keys go through this class, so that Ctrl+C is noticed while a command
/// runs and keys typed meanwhile are kept for the next line.
/// </summary>
internal sealed class ConsoleScreen : ILineScreen
{
    private static readonly TimeSpan s_pollInterval = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan s_hiddenPollInterval = TimeSpan.FromMilliseconds(100);

    private readonly Queue<ConsoleKeyInfo> _typedAhead = new();

    public int Width => Console.WindowWidth;

    public int Height => Console.WindowHeight;

    public int CursorLeft => Console.CursorLeft;

    public int CursorTop => Console.CursorTop;

    public ConsoleKeyInfo ReadKey()
    {
        while (!WaitForKey(TimeSpan.FromMinutes(1)))
        {
        }

        return _typedAhead.TryDequeue(out ConsoleKeyInfo key) ? key : Console.ReadKey(intercept: true);
    }

    public bool WaitForKey(TimeSpan timeout)
    {
        long end = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        while (_typedAhead.Count == 0 && !Console.KeyAvailable)
        {
            if (Environment.TickCount64 >= end)
            {
                return false;
            }

            // Sleeping leaves the processor to the others. Nobody types on a console that is not shown.
            Thread.Sleep(SessionManager.Current?.IsActive ?? true ? s_pollInterval : s_hiddenPollInterval);
        }

        return true;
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
        Console.Write(ConsoleCodePage.Encode(text));
    }

    public void Write(string text, ConsoleColor color)
    {
        Console.ForegroundColor = color;
        Console.Write(ConsoleCodePage.Encode(text));
        Console.ForegroundColor = ConsoleColor.White;
    }

    public void SetCursorVisible(bool isVisible) => Console.CursorVisible = isVisible;

    public static void WritePrompt(string text)
    {
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.Write(ConsoleCodePage.Encode(text));
        Console.ForegroundColor = ConsoleColor.White;
    }

    public void SetCursor(int left, int top) => Console.SetCursorPosition(left, top);

    public void Clear() => Console.Clear();
}
