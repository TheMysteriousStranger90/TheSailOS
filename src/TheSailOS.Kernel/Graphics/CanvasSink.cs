using Avalonia;
using Cosmos.Kernel.HAL.Devices.Display;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Sessions;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Platform;

namespace TheSailOS.Kernel.Graphics;

/// <summary>
/// Shows the frames of Avalonia on the screen and draws the mouse pointer over them. <see cref="Canvas.Display"/> copies the
/// whole picture, 4 MB for each movement of the mouse, so only what has changed goes to the screen here.
/// </summary>
internal sealed class CanvasSink(Canvas canvas) : IFrameSink
{
    private int[] _screen = GetPixels(canvas);

    private bool _wasHidden;
    private PointerShape? _shape;
    private PixelPoint _position;

    public int Width => canvas.Width;

    public int Height => canvas.Height;

    /// <summary>False while another console is shown; it uses the same canvas.</summary>
    public static bool IsVisible => SessionManager.Primary?.IsActive ?? true;

    /// <summary>The screen has another size, and with it the canvas another buffer.</summary>
    public void FollowDisplay()
    {
        _screen = GetPixels(canvas);
        _shape = null;
    }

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

        if (_shape is { } shape)
        {
            shape.DrawOver(frame, _screen, _position.X, _position.Y);
            Show([.. changed, shape.GetArea(_position.X, _position.Y)]);
        }
        else
        {
            Show(changed);
        }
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

        PixelRect before = _shape?.GetArea(_position.X, _position.Y) ?? default;
        if (_shape is not null)
        {
            Copy(frame, Clip(before));
        }

        (_position, _shape) = (position, shape);
        if (_wasHidden)
        {
            Present(frame, []);
            return;
        }

        shape.DrawOver(frame, _screen, x, y);
        Show([before, shape.GetArea(x, y)]);
    }

    /// <summary>Brings parts of the picture from the memory of the canvas to the screen.</summary>
    private void Show(IReadOnlyList<PixelRect> areas)
    {
        if (DisplayManager.Primary is not { } device
            || !device.TryGetFacet(out IDisplay? display)
            || display.Mode is not { BitsPerPixel: 32 } mode || mode.Width != Width || mode.Height != Height
            || display.Framebuffer is not { } memory || memory.Length < (ulong)mode.Height * (ulong)mode.Pitch)
        {
            // Another kind of screen. Cosmos knows what to do with it.
            canvas.Display();
            return;
        }

        try
        {
            Span<int> target = memory.As<int>();
            int pitch = mode.Pitch / sizeof(int);
            foreach (PixelRect area in areas)
            {
                PixelRect visible = Clip(area);
                if (visible.Width <= 0 || visible.Height <= 0)
                {
                    continue;
                }

                for (int y = visible.Y; y < visible.Bottom; y++)
                {
                    _screen.AsSpan((y * Width) + visible.X, visible.Width).CopyTo(target[((y * pitch) + visible.X)..]);
                }

                display.Flush(visible.X, visible.Y, visible.Width, visible.Height);
            }
        }
        catch (InvalidOperationException)
        {
            // Another driver is just taking the screen over. The next frame finds it.
        }
    }

    private static int[] GetPixels(Canvas canvas) => canvas.GetBuffer() ?? throw new InvalidOperationException("The canvas has no pixel buffer.");

    private PixelRect Clip(PixelRect area) => area.Intersect(new PixelRect(0, 0, Width, Height));

    private void Copy(PixelBuffer frame, PixelRect area)
    {
        for (int y = area.Y; y < area.Bottom; y++)
        {
            Array.Copy(frame.Pixels, (y * Width) + area.X, _screen, (y * Width) + area.X, area.Width);
        }
    }
}
