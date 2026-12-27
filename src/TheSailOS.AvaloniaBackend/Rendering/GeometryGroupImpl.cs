using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

internal sealed class GeometryGroupImpl(IReadOnlyList<GeometryImpl> children, FillRule fillRule) : GeometryImpl
{
    public override FillRule FillRule => fillRule;

    public override void AppendTo(FlatPath target, Matrix transform)
    {
        foreach (GeometryImpl child in children)
        {
            child.AppendTo(target, transform);
        }
    }
}
