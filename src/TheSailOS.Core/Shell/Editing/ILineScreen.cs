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

    void Write(string text);

    void SetCursor(int left, int top);

    void Clear();
}
