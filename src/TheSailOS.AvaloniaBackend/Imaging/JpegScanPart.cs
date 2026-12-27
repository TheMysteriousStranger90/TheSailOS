namespace TheSailOS.AvaloniaBackend.Imaging;

/// <summary>A colour in a scan with the tables for it.</summary>
internal sealed record JpegScanPart(JpegComponent Component, JpegHuffmanTable? DcTable, JpegHuffmanTable? AcTable)
{
    /// <summary>The value the next one is a difference to.</summary>
    public int Previous { get; set; }
}
