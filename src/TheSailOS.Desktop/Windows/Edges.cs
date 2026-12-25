using TheSailOS.Core.Windowing;

namespace TheSailOS.Desktop.Windows;

/// <summary>The sides and corners of a window for the view.</summary>
public static class Edges
{
    public static WindowEdges Left => WindowEdges.Left;

    public static WindowEdges Top => WindowEdges.Top;

    public static WindowEdges Right => WindowEdges.Right;

    public static WindowEdges Bottom => WindowEdges.Bottom;

    public static WindowEdges TopLeft => WindowEdges.Top | WindowEdges.Left;

    public static WindowEdges TopRight => WindowEdges.Top | WindowEdges.Right;

    public static WindowEdges BottomLeft => WindowEdges.Bottom | WindowEdges.Left;

    public static WindowEdges BottomRight => WindowEdges.Bottom | WindowEdges.Right;
}
