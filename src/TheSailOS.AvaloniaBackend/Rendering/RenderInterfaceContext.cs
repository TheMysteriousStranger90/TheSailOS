using Avalonia;
using Avalonia.Platform;
using Avalonia.Platform.Surfaces;

namespace TheSailOS.AvaloniaBackend.Rendering;

internal sealed class RenderInterfaceContext : IPlatformRenderInterfaceContext
{
    public bool IsLost => false;

    public IReadOnlyDictionary<Type, object> PublicFeatures { get; } = new Dictionary<Type, object>();

    public PixelSize? MaxOffscreenRenderTargetPixelSize => null;

    public IRenderTarget CreateRenderTarget(IEnumerable<IPlatformRenderSurface> surfaces) =>
        new FrameRenderTarget(surfaces.OfType<FrameSurface>().FirstOrDefault()
            ?? throw new NotSupportedException("This backend draws only to a FrameSurface."));

    public IDrawingContextLayerImpl CreateOffscreenRenderTarget(PixelSize pixelSize, Vector scaling, bool enableTextAntialiasing) =>
        new LayerImpl(pixelSize, scaling * 96);

    public object? TryGetFeature(Type featureType) => null;

    public void Dispose()
    {
    }
}
