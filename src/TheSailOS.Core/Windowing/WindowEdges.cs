namespace TheSailOS.Core.Windowing;

/// <summary>The sides of a window that follow the mouse when it is resized.</summary>
[Flags]
public enum WindowEdges
{
    None = 0,
    Left = 1,
    Top = 2,
    Right = 4,
    Bottom = 8,
}
