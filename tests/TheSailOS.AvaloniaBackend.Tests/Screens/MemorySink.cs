using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Platform;

namespace TheSailOS.AvaloniaBackend.Tests.Screens;

internal sealed class MemorySink(int width, int height) : IFrameSink
{
    public int Width => width;

    public int Height => height;

    public int FrameCount { get; private set; }

    public void Present(PixelBuffer frame) => FrameCount++;
}
