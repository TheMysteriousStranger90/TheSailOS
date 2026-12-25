using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Sessions;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Platform;

namespace TheSailOS.Kernel.Graphics;

/// <summary>Shows the frames of Avalonia on the screen and draws the mouse pointer over them.</summary>
internal sealed class CanvasSink(Canvas canvas) : IFrameSink
{
    private const uint Outline = 0xFF000000;
    private const uint Inside = 0xFFFFFFFF;

    private static readonly string[] s_pointer =
    [
        "X",
        "XX",
        "X.X",
        "X..X",
        "X...X",
        "X....X",
        "X.....X",
        "X......X",
        "X.......X",
        "X........X",
        "X.....XXXXX",
        "X..X..X",
        "X.X X..X",
        "XX  X..X",
        "X    X..X",
        "     X..X",
        "      XX",
    ];

    private const int PointerWidth = 11;

    private readonly int[] _screen = canvas.GetBuffer()
        ?? throw new InvalidOperationException("The canvas has no pixel buffer.");

    private bool _wasHidden;
    private int _pointerX;
    private int _pointerY;

    public int Width => canvas.Width;

    public int Height => canvas.Height;

    /// <summary>False while another console is shown; it uses the same canvas.</summary>
    private static bool IsVisible => SessionManager.Primary?.IsActive ?? true;

    public void Present(PixelBuffer frame)
    {
        _wasHidden = !IsVisible;
        if (_wasHidden)
        {
            return;
        }

        frame.Pixels.CopyTo(_screen, 0);
        DrawPointer();
        canvas.Display();
    }

    /// <summary>Moves the pointer without a new frame: only the pixels it covered are repaired.</summary>
    public void MovePointer(PixelBuffer frame, int x, int y)
    {
        if (!IsVisible)
        {
            _wasHidden = true;
            return;
        }

        if (_wasHidden)
        {
            // The other console has painted over the picture.
            Present(frame);
        }

        if (x == _pointerX && y == _pointerY)
        {
            return;
        }

        int width = Math.Min(PointerWidth, Width - _pointerX);
        for (int row = _pointerY; row < Math.Min(_pointerY + s_pointer.Length, Height); row++)
        {
            Array.Copy(frame.Pixels, (row * Width) + _pointerX, _screen, (row * Width) + _pointerX, width);
        }

        _pointerX = x;
        _pointerY = y;
        DrawPointer();
        canvas.Display();
    }

    private void DrawPointer()
    {
        for (int row = 0; row < s_pointer.Length && _pointerY + row < Height; row++)
        {
            string line = s_pointer[row];
            for (int column = 0; column < line.Length && _pointerX + column < Width; column++)
            {
                if (line[column] != ' ')
                {
                    _screen[((_pointerY + row) * Width) + _pointerX + column] = (int)(line[column] == 'X' ? Outline : Inside);
                }
            }
        }
    }
}
