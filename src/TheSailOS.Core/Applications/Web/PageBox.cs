namespace TheSailOS.Core.Applications.Web;

/// <summary>The room an element takes on the page.</summary>
public sealed class PageBox(HtmlNode node, double x, double y, double width)
{
    public HtmlNode Node => node;

    public double X => x;

    public double Y { get; internal set; } = y;

    public double Width => width;

    public double Height { get; internal set; }

    public bool Contains(double left, double top) => left >= X && left < X + Width && top >= Y && top < Y + Height;
}
