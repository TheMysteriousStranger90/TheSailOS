using System.Text;
using TheSailOS.Core.Consoles;

namespace TheSailOS.Kernel;

/// <summary>A <see cref="TextWriter"/> over the kernel console that writes in one colour.</summary>
internal sealed class ConsoleWriter(ConsoleColor color) : TextWriter
{
    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value) => Write(value.ToString());

    public override void Write(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        ConsoleColor previous = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.Write(ConsoleCodePage.Encode(value));
        Console.ForegroundColor = previous;
    }

    public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

    public override void WriteLine(string? value) => Write(value + "\n");
}
