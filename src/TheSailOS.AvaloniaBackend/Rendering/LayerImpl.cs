using Avalonia;
using Avalonia.Platform;

namespace TheSailOS.AvaloniaBackend.Rendering;

internal sealed class LayerImpl(PixelSize size, Vector dpi) : BitmapImpl(size, dpi), IDrawingContextLayerImpl
{
    public bool CanBlit => true;

    public bool IsCorrupted => false;

    public void Blit(IDrawingContextImpl context)
    {
        Matrix previous = context.Transform;
        context.Transform = Matrix.Identity;
        var area = new Rect(PixelSize.ToSize(1));
        context.DrawBitmap(this, 1, area, area);
        context.Transform = previous;
    }
}
