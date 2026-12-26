namespace TheSailOS.Core.Consoles;

/// <summary>One character of a terminal. There are many thousands of them, so the colour takes one byte.</summary>
public readonly record struct TerminalCell(char Character, byte ColorNumber)
{
    public TerminalCell(char character, ConsoleColor color)
        : this(character, (byte)color)
    {
    }

    public ConsoleColor Color => (ConsoleColor)ColorNumber;
}
