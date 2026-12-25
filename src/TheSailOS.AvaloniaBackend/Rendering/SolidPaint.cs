namespace TheSailOS.AvaloniaBackend.Rendering;

internal sealed class SolidPaint(uint color) : Paint
{
    public override uint? SolidColor => color;

    public override uint ColorAt(int x, int y) => color;
}
