using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>The display. The kernel implements it over the Cosmos canvas, tests over memory.</summary>
public interface IFrameSink
{
    int Width { get; }

    int Height { get; }

    /// <summary>Puts a finished frame on the screen.</summary>
    void Present(PixelBuffer frame);
}
