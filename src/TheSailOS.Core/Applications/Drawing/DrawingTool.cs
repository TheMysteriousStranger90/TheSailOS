namespace TheSailOS.Core.Applications.Drawing;

public enum DrawingTool
{
    /// <summary>Hard edges, one pixel for each pixel.</summary>
    Pencil,

    /// <summary>Round and soft.</summary>
    Brush,
    Eraser,
    Fill,
    Line,
    Rectangle,
    Ellipse,

    /// <summary>Takes a colour from the picture.</summary>
    Picker,
}
