using Avalonia;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Sessions;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Platform;

namespace TheSailOS.Kernel.Graphics;

/// <summary>Shows the frames of Avalonia on the screen and draws the mouse pointer over them.</summary>
internal sealed class CanvasSink(Canvas canvas) : IFrameSink
{
    private readonly int[] _screen = canvas.GetBuffer()
        ?? throw new InvalidOperationException("The canvas has no pixel buffer.");

    private bool _wasHidden;
    private PointerShape? _shape;
    private PixelPoint _position;

    public int Width => canvas.Width;

    public int Height => canvas.Height;

    /// <summary>False while another console is shown; it uses the same canvas.</summary>
    public static bool IsVisible => SessionManager.Primary?.IsActive ?? true;

    public void Present(PixelBuffer frame, IReadOnlyList<PixelRect> changed)
    {
        if (!IsVisible)
        {
            _wasHidden = true;
            return;
        }

        if (_wasHidden)
        {
            // The other console has painted over the picture.
            _wasHidden = false;
            changed = [new PixelRect(0, 0, Width, Height)];
        }

        foreach (PixelRect rect in changed)
        {
            Copy(frame, rect);
        }

        _shape?.DrawOver(frame, _screen, _position.X, _position.Y);
        canvas.Display();
    }

    /// <summary>Moves the pointer without a new frame: only the pixels it covered are repaired.</summary>
    public void MovePointer(PixelBuffer frame, PointerShape shape, int x, int y)
    {
        if (!IsVisible)
        {
            _wasHidden = true;
            return;
        }

        var position = new PixelPoint(x, y);
        if (!_wasHidden && position == _position && ReferenceEquals(shape, _shape))
        {
            return;
        }

        if (_shape is { } old)
        {
            Copy(frame, old.GetArea(_position.X, _position.Y).Intersect(new PixelRect(0, 0, Width, Height)));
        }

        (_position, _shape) = (position, shape);
        if (_wasHidden)
        {
            Present(frame, []);
            return;
        }

        shape.DrawOver(frame, _screen, x, y);
        canvas.Display();
    }

    private void Copy(PixelBuffer frame, PixelRect area)
    {
        for (int y = area.Y; y < area.Bottom; y++)
        {
            Array.Copy(frame.Pixels, (y * Width) + area.X, _screen, (y * Width) + area.X, area.Width);
        }
    }
}
