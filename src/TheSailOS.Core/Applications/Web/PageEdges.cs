namespace TheSailOS.Core.Applications.Web;

/// <summary>Four lengths around a box.</summary>
public readonly record struct PageEdges(double Top, double Right, double Bottom, double Left)
{
    public double Width => Left + Right;

    public double Height => Top + Bottom;

    public bool IsEmpty => this == default;
}
