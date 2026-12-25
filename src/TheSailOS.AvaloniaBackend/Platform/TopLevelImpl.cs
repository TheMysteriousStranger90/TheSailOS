using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform;
using Avalonia.Platform.Surfaces;
using Avalonia.Rendering.Composition;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>The only window of the system: it fills the screen, and popups are drawn inside it.</summary>
internal sealed class TopLevelImpl(Compositor compositor, FrameSurface surface) : ITopLevelImpl
{
    public IInputRoot? InputRoot { get; private set; }

    public Compositor Compositor => compositor;

    public IPlatformRenderSurface[] Surfaces { get; } = [surface];

    public Size ClientSize => new(surface.Buffer.Width, surface.Buffer.Height);

    public double DesktopScaling => 1;

    public double RenderScaling => 1;

    public IPlatformHandle? Handle => null;

    public WindowTransparencyLevel TransparencyLevel => WindowTransparencyLevel.None;

    public AcrylicPlatformCompensationLevels AcrylicCompensationLevels { get; } = new(1, 1, 1);

    public Action<RawInputEventArgs>? Input { get; set; }

    public Action<ITopLevelImpl.PaintOptions?>? Paint { get; set; }

    public Action<Size, WindowResizeReason>? Resized { get; set; }

    public Action<double>? ScalingChanged { get; set; }

    public Action<WindowTransparencyLevel>? TransparencyLevelChanged { get; set; }

    public Action? Closed { get; set; }

    public Action? LostFocus { get; set; }

    public void SetInputRoot(IInputRoot inputRoot) => InputRoot = inputRoot;

    public Point PointToClient(PixelPoint point) => point.ToPoint(1);

    public PixelPoint PointToScreen(Point point) => PixelPoint.FromPoint(point, 1);

    public IPopupImpl? CreatePopup() => null;

    public void SetCursor(ICursorImpl? cursor)
    {
    }

    public void SetTransparencyLevelHint(IReadOnlyList<WindowTransparencyLevel> transparencyLevels)
    {
    }

    public void SetFrameThemeVariant(PlatformThemeVariant? themeVariant)
    {
    }

    public object? TryGetFeature(Type featureType) => null;

    public void Dispose()
    {
    }
}
