using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

internal sealed class TransformedGeometry(GeometryImpl source, Matrix transform) : GeometryImpl, ITransformedGeometryImpl
{
    public IGeometryImpl SourceGeometry => source;

    public Matrix Transform => transform;

    public override FillRule FillRule => source.FillRule;

    public override void AppendTo(FlatPath target, Matrix outer) => source.AppendTo(target, transform * outer);
}
