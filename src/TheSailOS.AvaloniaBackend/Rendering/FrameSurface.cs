using Avalonia;
using Avalonia.Platform.Surfaces;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>The screen as Avalonia sees it: one buffer that keeps its contents between frames.</summary>
internal sealed class FrameSurface(PixelBuffer buffer) : IPlatformRenderSurface
{
    private bool _isNew;

    /// <summary>What is drawn into. Another one, for another size of the screen, begins without a picture.</summary>
    public PixelBuffer Buffer
    {
        get;
        set
        {
            field = value;
            _isNew = true;
        }
    } = buffer;

    public bool IsReady => true;

    /// <summary>Raised with the changed pixels after a frame is drawn, before anything is on the screen.</summary>
    public event Action<IReadOnlyList<PixelRect>>? FrameDrawn;

    /// <summary>How long the last frame took to draw.</summary>
    public TimeSpan DrawingTime { get; private set; }

    /// <summary>Whether the buffer still has the last frame. If not, everything has to be drawn.</summary>
    public bool TakeIsRetained()
    {
        bool isRetained = !_isNew;
        _isNew = false;
        return isRetained;
    }

    public void OnFrameDrawn(IReadOnlyList<PixelRect> changed, TimeSpan drawingTime)
    {
        DrawingTime = drawingTime;
        FrameDrawn?.Invoke(changed);
    }
}
