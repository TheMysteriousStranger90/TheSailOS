namespace TheSailOS.Core.Shell.Editing;

/// <summary>The part of a console that commands and the line editor need. A full line continues on the next one.</summary>
public interface ILineScreen
{
    int Width { get; }

    int Height { get; }

    int CursorLeft { get; }

    int CursorTop { get; }

    /// <summary>Waits for a key and does not show it.</summary>
    ConsoleKeyInfo ReadKey();

    /// <summary>Waits for a key without taking it.</summary>
    /// <returns>False if no key came in this time.</returns>
    bool WaitForKey(TimeSpan timeout);

    void Write(string text);

    void Write(string text, ConsoleColor color);

    void SetCursor(int left, int top);

    void SetCursorVisible(bool isVisible);

    void Clear();
}
