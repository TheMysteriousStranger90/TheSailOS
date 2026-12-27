using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Platform;
using Avalonia.Platform.Surfaces;
using Avalonia.Rendering.Composition;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>The only window of the system: it fills the screen, and popups are drawn inside it.</summary>
internal sealed class TopLevelImpl(Compositor compositor, FrameSurface surface) : ITopLevelImpl
{
    private readonly MemoryClipboard _clipboard = new();

    public MemoryClipboard Clipboard => _clipboard;

    /// <summary>Raised when the pointer moves over something that asks for another shape.</summary>
    public event Action? CursorChanged;

    public ICursorImpl? Cursor { get; private set; }

    public IInputRoot? InputRoot { get; private set; }

    public Compositor Compositor => compositor;

    public IPlatformRenderSurface[] Surfaces { get; } = [surface];

    public Size ClientSize => new(surface.Buffer.Width / RenderScaling, surface.Buffer.Height / RenderScaling);

    public double DesktopScaling => RenderScaling;

    /// <summary>How many pixels one unit of a view has.</summary>
    public double RenderScaling { get; private set; } = 1;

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

    public Point PointToClient(PixelPoint point) => point.ToPoint(RenderScaling);

    public PixelPoint PointToScreen(Point point) => PixelPoint.FromPoint(point, RenderScaling);

    public IPopupImpl? CreatePopup() => null;

    public void SetScaling(double scaling)
    {
        RenderScaling = scaling;
        ScalingChanged?.Invoke(scaling);
        Resized?.Invoke(ClientSize, WindowResizeReason.DpiChange);
    }

    /// <summary>The surface has another buffer.</summary>
    public void NotifyResized() => Resized?.Invoke(ClientSize, WindowResizeReason.Unspecified);

    public void SetCursor(ICursorImpl? cursor)
    {
        Cursor = cursor;
        CursorChanged?.Invoke();
    }

    public void SetTransparencyLevelHint(IReadOnlyList<WindowTransparencyLevel> transparencyLevels)
    {
    }

    public void SetFrameThemeVariant(PlatformThemeVariant? themeVariant)
    {
    }

    public object? TryGetFeature(Type featureType) => featureType == typeof(IClipboard) ? _clipboard : null;

    public void Dispose()
    {
    }
}
