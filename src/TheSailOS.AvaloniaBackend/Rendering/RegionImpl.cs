using Avalonia;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>The parts of the screen that changed. Avalonia redraws only them.</summary>
internal sealed class RegionImpl : IPlatformRenderInterfaceRegion
{
    /// <summary>Replaced, not cleared, on a reset: a context may still hold the old one.</summary>
    public Region Region { get; private set; } = new();

    public bool IsEmpty => Region.Rects.Count == 0;

    public LtrbPixelRect Bounds => Convert(Region.Bounds);

    public IList<LtrbPixelRect> Rects => [.. Region.Rects.Select(Convert)];

    public void AddRect(LtrbPixelRect rect) => Region.Add(new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top));

    public void Reset() => Region = new Region();

    public bool Intersects(LtrbRect rect) =>
        Region.Rects.Any(own => own.X < rect.Right && own.Right > rect.Left && own.Y < rect.Bottom && own.Bottom > rect.Top);

    public bool Contains(Point pt) => Region.Rects.Any(rect => pt.X >= rect.X && pt.X < rect.Right && pt.Y >= rect.Y && pt.Y < rect.Bottom);

    public void Dispose()
    {
    }

    private static LtrbPixelRect Convert(PixelRect rect) => new() { Left = rect.X, Top = rect.Y, Right = rect.Right, Bottom = rect.Bottom };
}
