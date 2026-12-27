using System.Text;

namespace TheSailOS.Core.Packages.Ui;

/// <summary>What a package with a window prints. There is no terminal, so its user sees the last line in the window.</summary>
internal sealed class AppOutput(Action<string> show) : TextWriter
{
    private const int MaximumLine = 500;

    private readonly StringBuilder _line = new();

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
    {
        if (value != '\n')
        {
            if (_line.Length < MaximumLine)
            {
                _line.Append(value);
            }

            return;
        }

        show(_line.ToString());
        _line.Clear();
    }
}
