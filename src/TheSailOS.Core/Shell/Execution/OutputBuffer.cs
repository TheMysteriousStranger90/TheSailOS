using System.Text;

namespace TheSailOS.Core.Shell.Execution;

/// <summary>Collects what a command prints. It is limited, because an endless loop would otherwise use up the memory of the kernel.</summary>
internal sealed class OutputBuffer : TextWriter
{
    private const int MaximumLength = 8 * 1024 * 1024;

    private readonly StringBuilder _text = new();

    public OutputBuffer() => NewLine = "\n";

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
    {
        RequireSpace(1);
        _text.Append(value);
    }

    public override void Write(string? value)
    {
        RequireSpace(value?.Length ?? 0);
        _text.Append(value);
    }

    public override void Write(char[] buffer, int index, int count)
    {
        RequireSpace(count);
        _text.Append(buffer, index, count);
    }

    public override string ToString() => _text.ToString();

    private void RequireSpace(int count)
    {
        if (_text.Length + count > MaximumLength)
        {
            throw new IOException("The output is too long.");
        }
    }
}
