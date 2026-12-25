using Avalonia;
using Avalonia.Platform.Surfaces;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>The screen as Avalonia sees it: one buffer that keeps its contents between frames.</summary>
internal sealed class FrameSurface(PixelBuffer buffer) : IPlatformRenderSurface
{
    public PixelBuffer Buffer => buffer;

    public bool IsReady => true;

    /// <summary>Raised with the changed pixels after a frame is drawn, before anything is on the screen.</summary>
    public event Action<IReadOnlyList<PixelRect>>? FrameDrawn;

    /// <summary>How long the last frame took to draw.</summary>
    public TimeSpan DrawingTime { get; private set; }

    public void OnFrameDrawn(IReadOnlyList<PixelRect> changed, TimeSpan drawingTime)
    {
        DrawingTime = drawingTime;
        FrameDrawn?.Invoke(changed);
    }
}
