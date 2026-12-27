namespace TheSailOS.Core.Windowing;

/// <summary>Where a window stands: anywhere, or in a part of the desktop that it fills.</summary>
public enum WindowPlacement
{
    Normal,
    Maximized,
    Left,
    Right,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,

    /// <summary>Over the bars too, without a title bar.</summary>
    FullScreen,
}
