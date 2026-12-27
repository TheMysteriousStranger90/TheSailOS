namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>Receives the rows of a rasterized shape. Implemented by structs, so the calls are inlined.</summary>
internal interface ICoverageSink
{
    /// <param name="y">The pixel row.</param>
    /// <param name="left">The column of the first coverage value.</param>
    /// <param name="coverage">How much of each pixel the shape covers, from 0 to 255.</param>
    void Row(int y, int left, ReadOnlySpan<byte> coverage);
}
