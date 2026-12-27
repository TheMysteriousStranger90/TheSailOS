using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Platform;

namespace TheSailOS.Desktop.Tests.Screens;

/// <summary>A screen that copies only what it is told has changed, as the one of the kernel does.</summary>
internal sealed class MemorySink(int width, int height) : IFrameSink
{
    public int Width => Shown.Width;

    public int Height => Shown.Height;

    public int FrameCount { get; private set; }

    public PixelBuffer Shown { get; private set; } = new(width, height);

    public IReadOnlyList<PixelRect> LastChange { get; private set; } = [];

    public void Resize(int newWidth, int newHeight) => Shown = new PixelBuffer(newWidth, newHeight);

    public void Present(PixelBuffer frame, IReadOnlyList<PixelRect> changed)
    {
        FrameCount++;
        LastChange = [.. changed];
        foreach (PixelRect rect in changed)
        {
            for (int y = rect.Y; y < rect.Bottom; y++)
            {
                frame.Row(y).Slice(rect.X, rect.Width).CopyTo(Shown.Row(y)[rect.X..]);
            }
        }
    }
}
