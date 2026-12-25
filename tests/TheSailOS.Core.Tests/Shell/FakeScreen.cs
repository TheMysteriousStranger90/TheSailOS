using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Tests.Shell;

/// <summary>A console with a grid like the one of the kernel: it wraps full lines at once and scrolls at the bottom.</summary>
internal sealed class FakeScreen(int width, int height) : ILineScreen
{
    private readonly Queue<ConsoleKeyInfo> _keys = new();
    private readonly char[][] _cells = [.. Enumerable.Range(0, height).Select(_ => NewRow(width))];

    public int Width => width;

    public int Height => height;

    public int CursorLeft { get; private set; }

    public int CursorTop { get; private set; }

    /// <summary>The rows without spaces at the end and without empty rows at the bottom.</summary>
    public string Text => string.Join('\n', _cells.Select(row => new string(row).TrimEnd())).TrimEnd('\n');

    public int WaitingKeys => _keys.Count;

    public FakeScreen Type(string text)
    {
        foreach (char character in text)
        {
            _keys.Enqueue(character switch
            {
                '\n' => new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false),
                '\t' => new ConsoleKeyInfo('\t', ConsoleKey.Tab, false, false, false),
                _ => new ConsoleKeyInfo(character, ConsoleKey.NoName, false, false, false),
            });
        }

        return this;
    }

    public FakeScreen Press(ConsoleKey key, int times = 1, bool control = false)
    {
        for (int i = 0; i < times; i++)
        {
            _keys.Enqueue(new ConsoleKeyInfo('\0', key, false, false, control));
        }

        return this;
    }

    /// <summary>Called when somebody waits and no key is there.</summary>
    public Action? WhenIdle { get; set; }

    public ConsoleKeyInfo ReadKey()
    {
        while (WhenIdle is not null && !WaitForKey(TimeSpan.Zero))
        {
        }

        return _keys.Dequeue();
    }

    public bool WaitForKey(TimeSpan timeout)
    {
        if (_keys.Count == 0)
        {
            WhenIdle?.Invoke();
        }

        return _keys.Count > 0;
    }

    public void Write(string text, ConsoleColor color) => Write(text);

    public void SetCursorVisible(bool isVisible)
    {
    }

    public void Write(string text)
    {
        foreach (char character in text)
        {
            if (character != '\n')
            {
                _cells[CursorTop][CursorLeft++] = character;
            }

            if (character == '\n' || CursorLeft == width)
            {
                CursorLeft = 0;
                if (CursorTop < height - 1)
                {
                    CursorTop++;
                }
                else
                {
                    Array.Copy(_cells, 1, _cells, 0, height - 1);
                    _cells[^1] = NewRow(width);
                }
            }
        }
    }

    public void SetCursor(int left, int top)
    {
        Assert.InRange(left, 0, width - 1);
        Assert.InRange(top, 0, height - 1);
        (CursorLeft, CursorTop) = (left, top);
    }

    public void Clear()
    {
        foreach (char[] row in _cells)
        {
            Array.Fill(row, ' ');
        }

        (CursorLeft, CursorTop) = (0, 0);
    }

    private static char[] NewRow(int width)
    {
        char[] row = new char[width];
        Array.Fill(row, ' ');
        return row;
    }
}
