using Avalonia;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>Coverage that can be read row by row at any place; outside its bounds it is zero.</summary>
internal interface IRowMask
{
    PixelRect Bounds { get; }

    void GetRow(int x, int y, Span<byte> coverage);
}
