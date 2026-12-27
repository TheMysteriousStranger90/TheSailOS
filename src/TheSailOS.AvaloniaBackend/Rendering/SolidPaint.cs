namespace TheSailOS.AvaloniaBackend.Rendering;

internal sealed class SolidPaint(uint color) : Paint
{
    public override uint? SolidColor => color;

    public override void GetRow(int x, int y, Span<uint> colors) => colors.Fill(color);
}
