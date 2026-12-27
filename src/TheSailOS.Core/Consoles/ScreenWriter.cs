using System.Text;
using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Consoles;

/// <summary>A <see cref="TextWriter"/> that writes on a screen in one colour.</summary>
public sealed class ScreenWriter : TextWriter
{
    private readonly ILineScreen _screen;
    private readonly ConsoleColor _color;

    public ScreenWriter(ILineScreen screen, ConsoleColor color)
    {
        _screen = screen;
        _color = color;
        NewLine = "\n";
    }

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value) => Write(value.ToString());

    public override void Write(string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            _screen.Write(value, _color);
        }
    }

    public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

    public override void WriteLine(string? value) => Write(value + "\n");
}
