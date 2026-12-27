using System.Diagnostics;
using Avalonia.Platform;

namespace TheSailOS.AvaloniaBackend.Rendering;

internal sealed class FrameRenderTarget(FrameSurface surface) : IRenderTarget
{
    /// <summary>The buffer keeps the previous frame, so Avalonia redraws only what changed, without a layer of its own.</summary>
    public RenderTargetProperties Properties => new()
    {
        RetainsPreviousFrameContents = true,
        IsSuitableForDirectRendering = true,
    };

    public PlatformRenderTargetState PlatformRenderTargetState => PlatformRenderTargetState.Ready;

    public IDrawingContextImpl CreateDrawingContext(IRenderTarget.RenderTargetSceneInfo sceneInfo, out RenderTargetDrawingContextProperties properties)
    {
        properties = new RenderTargetDrawingContextProperties { PreviousFrameIsRetained = surface.TakeIsRetained() };
        long start = Stopwatch.GetTimestamp();
        return new DrawingContextImpl(surface.Buffer, context => surface.OnFrameDrawn(context.Painted.Rects, Stopwatch.GetElapsedTime(start)));
    }

    public void Dispose()
    {
    }
}
