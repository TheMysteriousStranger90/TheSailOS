using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>The display. The kernel implements it over the Cosmos canvas, tests over memory.</summary>
public interface IFrameSink
{
    int Width { get; }

    int Height { get; }

    /// <summary>Puts a finished frame on the screen.</summary>
    /// <param name="frame">The whole picture.</param>
    /// <param name="changed">The parts that differ from the last frame; they do not overlap.</param>
    void Present(PixelBuffer frame, IReadOnlyList<PixelRect> changed);
}
